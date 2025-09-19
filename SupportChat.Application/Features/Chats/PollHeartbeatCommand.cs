using MediatR;
using SupportChat.Application.Abstractions.Clock;
using SupportChat.Application.Abstractions.Persistence;

namespace SupportChat.Application.Features.Chats
{
	public sealed record PollHeartbeatCommand(Guid ChatId) : IRequest<bool>;

	public sealed class PollHeartbeatHandler(
		ITimeProvider clock,
		IChatSessionStore store
	) : IRequestHandler<PollHeartbeatCommand, bool>
	{
		public async Task<bool> Handle(PollHeartbeatCommand request, CancellationToken ct)
		{
			var s = await store.GetAsync(request.ChatId, ct);
			if (s is null) return false;
			s.LastPollAt = clock.UtcNow;
			await store.UpdateAsync(s, ct);
			return true;
		}
	}
}
