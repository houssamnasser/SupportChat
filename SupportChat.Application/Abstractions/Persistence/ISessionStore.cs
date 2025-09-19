using SupportChat.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SupportChat.Application.Abstractions.Persistence
{
	public interface IChatSessionStore
	{
		Task CreateAsync(ChatSession session, CancellationToken ct);
		Task<ChatSession?> GetAsync(Guid id, CancellationToken ct);
		Task UpdateAsync(ChatSession session, CancellationToken ct);
		IAsyncEnumerable<ChatSession> ScanActiveAsync(CancellationToken ct);
	}
}
