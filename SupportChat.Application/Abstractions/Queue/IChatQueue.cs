namespace SupportChat.Application.Abstractions.Queue
{
	public interface IChatQueue
	{
		Task<long> EnqueueAsync(Guid chatId, CancellationToken ct);
		Task<Guid?> TryDequeueAsync(CancellationToken ct);
		Task<long> LengthAsync(CancellationToken ct);
		Task<long> PositionAheadAsync(Guid chatId, CancellationToken ct);
		Task RemoveFromPositionAsync(Guid chatId, CancellationToken ct);
	}
}
