using SupportChat.Application.Abstractions.Queue;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SupportChat.Tests.TestFakes
{
	public sealed class InMemoryChatQueue : IChatQueue
	{
		private readonly Queue<Guid> _fifo = new();
		private readonly LinkedList<Guid> _visible = new();

		public Task<long> EnqueueAsync(Guid chatId, CancellationToken ct)
		{ _fifo.Enqueue(chatId); _visible.AddLast(chatId); return Task.FromResult((long)_visible.Count); }

		public Task<Guid?> TryDequeueAsync(CancellationToken ct)
		{ return Task.FromResult(_fifo.Count > 0 ? (Guid?)_fifo.Dequeue() : null); }

		public Task<long> LengthAsync(CancellationToken ct) => Task.FromResult((long)_visible.Count);

		public Task<long> PositionAheadAsync(Guid chatId, CancellationToken ct)
		{
			long i = 0;
			for (var n = _visible.First; n != null; n = n.Next, i++)
				if (n.Value == chatId) return Task.FromResult(i);
			return Task.FromResult(0L);
		}

		public Task RemoveFromPositionAsync(Guid chatId, CancellationToken ct)
		{
			var node = _visible.Find(chatId);
			if (node != null) _visible.Remove(node);
			return Task.CompletedTask;
		}
	}
}
