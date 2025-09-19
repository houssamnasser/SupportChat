using SupportChat.Application.Abstractions;
using SupportChat.Application.Abstractions.Clock;
using SupportChat.Application.Abstractions.Queue;
using SupportChat.Application.Features.Chats;
using SupportChat.Domain.Entities;
using SupportChat.Infrastructure.Persistence;
using SupportChat.Infrastructure.Queue;
using SupportChat.Infrastructure.Teams;
using SupportChat.Infrastructure.Time;
using static SupportChat.Domain.Enums;
using AppSessionStore = SupportChat.Application.Abstractions.Persistence.IChatSessionStore;
using StackExchange.Redis;
using SupportChat.Web;
using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Infrastructure.Monitoring;
using SupportChat.Web.Background;
using SupportChat.Infrastructure.Options;

internal class Program
{
	private static void Main(string[] args)
	{
		var builder = WebApplication.CreateBuilder(args);

		builder.Services.Configure<RedisOptions>(builder.Configuration.GetSection("Redis"));

		// Redis connection
		builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
		{
			var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisOptions>>().Value;
			// Add basic resiliency
			var config = ConfigurationOptions.Parse(opts.ConnectionString);
			config.AbortOnConnectFail = false;
			config.ConnectRetry = 3;
			config.ReconnectRetryPolicy = new ExponentialRetry(5000);
			return ConnectionMultiplexer.Connect(config);
		});

		// Add services to the container.
		builder.Services.AddControllers().AddJsonOptions(o =>
		{
			o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
		});
		// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
		builder.Services.AddEndpointsApiExplorer();
		builder.Services.AddSwaggerGen();

		// Application
		builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(CreateChatCommand).Assembly));

		// Time & Team
		builder.Services.AddSingleton<ITimeProvider, SystemTimeProvider>();
		builder.Services.AddSingleton<ITeamRuntime, StaticTeamRuntime>();

		// Redis adapters
		builder.Services.AddSingleton<IChatQueue, RedisChatQueue>();
		builder.Services.AddSingleton<AppSessionStore, RedisSessionStore>();

		builder.Services.AddSingleton<IAgentLoadTracker, RedisAgentLoadTracker>();

		builder.Services.Configure<AutoPollerOptions>(builder.Configuration.GetSection("AutoPoller"));

		// Bootstrap Redis (create stream & consumer group if needed)
		builder.Services.AddHostedService<RedisBootstrapper>();
		builder.Services.AddHostedService<AutoPoller>();


		// Background workers
		builder.Services.AddHostedService<AssignmentWorker>();
		builder.Services.AddHostedService<HeartbeatMonitor>();
		//builder.Services.AddHostedService<AgentsBootstrapper>();


		var app = builder.Build();

		// Configure the HTTP request pipeline.
		if (app.Environment.IsDevelopment())
		{
			app.UseSwagger();
			app.UseSwaggerUI();
		}

		app.UseHttpsRedirection();

		app.UseAuthorization();

		app.MapControllers();

		app.Run();
	}
}

// the Background hosted services werekept here to centralize hosting
public class AssignmentWorker(
	ILogger<AssignmentWorker> log,
	IChatQueue queue,
	AppSessionStore store,
	ITeamRuntime team,
	ITimeProvider clock,
	IAgentLoadTracker tracker
) : BackgroundService
{
	// Preference order: fill lower seniority first
	private static readonly Seniority[] Order =
		{ Seniority.Junior, Seniority.OverflowJunior, Seniority.Mid, Seniority.Senior, Seniority.TeamLead };

	// Cache the on-duty agents grouped by seniority (stable IDs from StaticTeamRuntime)
	private readonly Dictionary<Seniority, List<Agent>> _byGroup =
		team.OnDutyAgents().GroupBy(a => a.Level).ToDictionary(g => g.Key, g => g.ToList());

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		// Initialize capacity tracker once with the stable agent set
		tracker.InitAgents(team.OnDutyAgents());

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				// Global capacity guard
				var capacity = team.EffectiveCapacity();
				var inUse = tracker.TotalAssigned();
				if (inUse >= capacity)
				{
					await Task.Delay(20, stoppingToken);
					continue;
				}

				// Pull next candidate chat (already in stream; still visible in ZSET)
				var chatId = await queue.TryDequeueAsync(stoppingToken);
				if (chatId is null)
				{
					await Task.Delay(20, stoppingToken);
					continue;
				}

				var chat = await store.GetAsync(chatId.Value, stoppingToken);
				if (chat is null || chat.Status != SessionStatus.Queued)
				{
					// Defensive: if we can’t load or it’s no longer queued, remove from position index to avoid “stuck” entries
					await queue.RemoveFromPositionAsync(chatId.Value, stoppingToken);
					await Task.Delay(5, stoppingToken);
					continue;
				}

				// Take a snapshot of current loads once per loop to avoid repeated calls
				var loads = tracker.Snapshot();

				// Pick next eligible agent by grouped preference
				Agent? chosen = null;
				foreach (var group in Order)
				{
					if (!_byGroup.TryGetValue(group, out var agents) || agents.Count == 0) continue;

					foreach (var a in agents)
					{
						//if (!a.AcceptingNew) continue;

						var cur = loads.FirstOrDefault(x => x.AgentId == a.Id);
						if (cur is null) continue;

						if (cur.Assigned < cur.MaxConcurrent)
						{
							chosen = a;
							break;
						}
					}
					if (chosen is not null) break;
				}

				if (chosen is null)
				{
					// No one has room right now; keep the item visible in queue position and try shortly
					await Task.Delay(10, stoppingToken);
					continue;
				}

				// Persist assignment first (source of truth)
				chat.Status = SessionStatus.Assigned;
				chat.AssignedAgentId = chosen.Id;
				await store.UpdateAsync(chat, stoppingToken);

				// Reflect capacity usage and remove from position index now that assignment is committed
				tracker.Inc(chosen.Id);
				await queue.RemoveFromPositionAsync(chat.Id, stoppingToken);

				// Tiny backoff to avoid a busy loop
				await Task.Delay(5, stoppingToken);
			}
			catch (OperationCanceledException)
			{
				// shutting down
				break;
			}
			catch (Exception ex)
			{
				// don’t crash the worker; log and continue
				log.LogError(ex, "Assignment loop error");
				await Task.Delay(50, stoppingToken);
			}
		}
	}
}

public class HeartbeatMonitor(
	ILogger<HeartbeatMonitor> log,
	AppSessionStore store,
	ITimeProvider clock,
	IAgentLoadTracker tracker
) : BackgroundService
{
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		while (!stoppingToken.IsCancellationRequested)
		{
			await foreach (var s in store.ScanActiveAsync(stoppingToken))
			{
				if (clock.UtcNow - s.LastPollAt >= Timeout)
				{
					s.Status = SessionStatus.Inactive;
					if (s.AssignedAgentId is Guid aid) tracker.Dec(aid);
					await store.UpdateAsync(s, stoppingToken);
				}
			}
			await Task.Delay(1000, stoppingToken);
		}
	}
}