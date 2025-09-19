using StackExchange.Redis;
using SupportChat.Application.Abstractions.Persistence;
using SupportChat.Domain.Entities;
using static SupportChat.Domain.Enums;

namespace SupportChat.Infrastructure.Persistence
{
	public sealed class RedisSessionStore : IChatSessionStore
	{
		private const string SessionsSetKey = "chat:sessions"; // set of all session GUIDs

		private readonly IDatabase _db;
		public RedisSessionStore(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

		private static string Key(Guid id) => $"chat:session:{id}";

		public async Task CreateAsync(ChatSession s, CancellationToken ct)
		{
			var hash = new HashEntry[]
			{
			new("Id", s.Id.ToString()),
			new("CreatedAt", s.CreatedAt.ToUnixTimeSeconds()),
			new("LastPollAt", s.LastPollAt.ToUnixTimeSeconds()),
			new("Status", s.Status.ToString()),
			new("AssignedAgentId", s.AssignedAgentId?.ToString() ?? "")
			};
			await _db.HashSetAsync(Key(s.Id), hash);
			await _db.SetAddAsync(SessionsSetKey, s.Id.ToString());
		}

		public async Task<ChatSession?> GetAsync(Guid id, CancellationToken ct)
		{
			var entries = await _db.HashGetAllAsync(Key(id));
			if (entries.Length == 0) return null;

			var map = entries.ToDictionary(e => (string)e.Name!, e => (string?)e.Value);
			return new ChatSession
			{
				Id = Guid.Parse(map["Id"]!),
				CreatedAt = DateTimeOffset.FromUnixTimeSeconds(long.Parse(map["CreatedAt"]!)),
				LastPollAt = DateTimeOffset.FromUnixTimeSeconds(long.Parse(map["LastPollAt"]!)),
				Status = Enum.Parse<SessionStatus>(map["Status"]!),
				AssignedAgentId = string.IsNullOrEmpty(map["AssignedAgentId"]) ? null : Guid.Parse(map["AssignedAgentId"]!)
			};
		}

		public async Task UpdateAsync(ChatSession s, CancellationToken ct)
		{
			var hash = new HashEntry[]
			{
			new("LastPollAt", s.LastPollAt.ToUnixTimeSeconds()),
			new("Status", s.Status.ToString()),
			new("AssignedAgentId", s.AssignedAgentId?.ToString() ?? "")
			};
			await _db.HashSetAsync(Key(s.Id), hash);
		}

		public async IAsyncEnumerable<ChatSession> ScanActiveAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
		{
			// SMEMBERS + HGETALL per id (works against any Redis deployment)
			var ids = await _db.SetMembersAsync(SessionsSetKey);
			foreach (var idVal in ids)
			{
				if (ct.IsCancellationRequested) yield break;
				if (!Guid.TryParse(idVal.ToString(), out var id)) continue;

				var s = await GetAsync(id, ct);
				if (s is { Status: SessionStatus.Queued or SessionStatus.Assigned })
					yield return s;

				await Task.Yield();
			}
		}
	}
}
