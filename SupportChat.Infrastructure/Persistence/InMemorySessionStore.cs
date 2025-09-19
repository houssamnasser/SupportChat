using SupportChat.Application.Abstractions.Persistence;
using SupportChat.Domain.Entities;
using System.Collections.Concurrent;
using static SupportChat.Domain.Enums;

namespace SupportChat.Infrastructure.Persistence
{
	public sealed class InMemorySessionStore : IChatSessionStore
	{
		private readonly ConcurrentDictionary<Guid, ChatSession> _db = new();

		public Task CreateAsync(ChatSession s, CancellationToken ct)
		{ _db.TryAdd(s.Id, s); return Task.CompletedTask; }

		public Task<ChatSession?> GetAsync(Guid id, CancellationToken ct)
		{ _db.TryGetValue(id, out var s); return Task.FromResult(s); }

		public Task UpdateAsync(ChatSession s, CancellationToken ct)
		{ _db[s.Id] = s; return Task.CompletedTask; }

		public async IAsyncEnumerable<ChatSession> ScanActiveAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
		{
			foreach (var s in _db.Values)
			{
				if (ct.IsCancellationRequested) yield break;
				if (s.Status is SessionStatus.Queued or SessionStatus.Assigned)
					yield return s;
				await Task.Yield();
			}
		}
	}
}
