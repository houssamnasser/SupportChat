using Microsoft.Extensions.Options;
using StackExchange.Redis;
using SupportChat.Infrastructure.Options;

namespace SupportChat.Web
{
	public sealed class RedisBootstrapper(
		ILogger<RedisBootstrapper> log,
		IConnectionMultiplexer mux,
		IOptions<RedisOptions> options
	) : IHostedService
	{
		public async Task StartAsync(CancellationToken cancellationToken)
		{
			var db = mux.GetDatabase();
			var cfg = options.Value.Queue;
			var stream = cfg.StreamKey;    // e.g. "chat:queue:teamA"
			var group = cfg.Group;        // e.g. "assigner"

			try
			{
				// Idempotent create: MKSTREAM will create the stream if missing.
				// Use "0" so the group can read existing backlog after a restart.
				await db.ExecuteAsync("XGROUP", "CREATE", stream, group, "0", "MKSTREAM");
				log.LogInformation("Redis stream group ensured: {Stream} / {Group}", stream, group);
			}
			catch (RedisServerException ex) when (ex.Message.StartsWith("BUSYGROUP"))
			{
				// Group already exists – that's fine.
				log.LogInformation("Redis stream group already exists: {Stream} / {Group}", stream, group);
			}
		}

		public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
	}
}
