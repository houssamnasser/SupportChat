using Microsoft.Extensions.Options;
using StackExchange.Redis;
using SupportChat.Application.Abstractions.Queue;
using SupportChat.Infrastructure.Options;

namespace SupportChat.Infrastructure.Queue
{
	public sealed class RedisChatQueue : IChatQueue
	{
		private readonly IDatabase _db;
		private readonly string _streamKey;
		private readonly string _group;
		private readonly string _consumer;
		private readonly string _zsetKey;

		public RedisChatQueue(IConnectionMultiplexer mux, IOptions<RedisOptions> options)
		{
			_db = mux.GetDatabase();
			var cfg = options.Value.Queue;
			_streamKey = cfg.StreamKey;
			_group = cfg.Group;
			_consumer = cfg.Consumer;
			_zsetKey = $"{_streamKey}:zset";     // e.g., chat:queue:teamA:zset
		}

		public async Task<long> EnqueueAsync(Guid chatId, CancellationToken ct)
		{
			var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			await _db.StreamAddAsync(_streamKey, new NameValueEntry[]
			{
			new("chatId", chatId.ToString()),
			new("ts", nowMs)
			});

			await _db.SortedSetAddAsync(_zsetKey, chatId.ToString(), nowMs);
			return await LengthAsync(ct);
		}

		public Task<long> LengthAsync(CancellationToken ct) => _db.SortedSetLengthAsync(_zsetKey);

		public async Task<Guid?> TryDequeueAsync(CancellationToken ct)
		{
			var res = await _db.StreamReadGroupAsync(_streamKey, _group, _consumer, ">", 1);
			if (res.Length == 0) return null;

			var idStr = res[0].Values.FirstOrDefault(x => x.Name == "chatId").Value;
			await _db.StreamAcknowledgeAsync(_streamKey, _group, res[0].Id);

			return Guid.TryParse(idStr, out var id) ? id : null;
		}

		public Task RemoveFromPositionAsync(Guid chatId, CancellationToken ct)
			=> _db.SortedSetRemoveAsync(_zsetKey, chatId.ToString());

		public async Task<long> PositionAheadAsync(Guid chatId, CancellationToken ct)
		{
			// SortedSetRankAsync returns Task<long?>; return 0 when item not found (i.e., already assigned).
			var rank = await _db.SortedSetRankAsync(_zsetKey, chatId.ToString(), Order.Ascending).ConfigureAwait(false);
			return rank.HasValue ? rank.Value : 0L;
		}
	}
}
