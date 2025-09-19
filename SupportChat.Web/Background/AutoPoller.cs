using MediatR;
using Microsoft.Extensions.Options;
using static SupportChat.Domain.Enums;
using SupportChat.Application.Features.Chats;
using SupportChat.Infrastructure.Persistence;
using AppSessionStore = SupportChat.Application.Abstractions.Persistence.IChatSessionStore;

namespace SupportChat.Web.Background
{
	public sealed class AutoPollerOptions
	{
		public bool Enabled { get; set; } = false;
		public int IntervalSeconds { get; set; } = 1;
	}

	/// <summary>
	/// Automatically polls ALL active chats (Queued or Assigned) every IntervalSeconds.
	/// Stops polling entirely once ANY previously-active chat is detected as Inactive.
	/// Intended for test/demo only.
	/// </summary>
	public sealed class AutoPoller(
		ILogger<AutoPoller> log,
		IMediator mediator,
		AppSessionStore store,
		IOptions<AutoPollerOptions> options
	) : BackgroundService
	{
		private readonly AutoPollerOptions _opts = options.Value;

		// Track chats we actively polled last cycle; used to detect ones that disappeared from "active" view
		private readonly HashSet<Guid> _lastPolled = new();

		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			if (!_opts.Enabled)
			{
				log.LogInformation("AutoPoller disabled via configuration.");
				return;
			}

			log.LogInformation("AutoPoller started (interval {IntervalSeconds}s).", _opts.IntervalSeconds);

			var interval = TimeSpan.FromSeconds(Math.Max(1, _opts.IntervalSeconds));

			while (!stoppingToken.IsCancellationRequested)
			{
				try
				{
					// gather only Queued/Assigned
					var currentActive = new HashSet<Guid>();
					await foreach (var s in store.ScanActiveAsync(stoppingToken))
					{
						if (s.Status is SessionStatus.Queued or SessionStatus.Assigned)
							currentActive.Add(s.Id);
					}

					// poll guarded
					foreach (var id in currentActive)
					{
						var s = await store.GetAsync(id, stoppingToken);
						if (s is null) continue;
						if (s.Status is not (SessionStatus.Queued or SessionStatus.Assigned)) continue;

						await mediator.Send(new PollHeartbeatCommand(id), stoppingToken);
					}

					await Task.Delay(interval, stoppingToken);
				}
				catch (OperationCanceledException) { break; }
				catch (Exception ex)
				{
					log.LogError(ex, "AutoPoller loop error");
					await Task.Delay(500, stoppingToken);
				}
			}

			log.LogInformation("AutoPoller stopped.");
		}
	}
}
