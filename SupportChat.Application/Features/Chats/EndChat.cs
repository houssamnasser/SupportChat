using MediatR;
using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Application.Abstractions.Persistence;
using static SupportChat.Domain.Enums;

namespace SupportChat.Application.Features.Chats
{
	public sealed record EndChatCommand(Guid ChatId) : IRequest<bool>;

	public sealed class EndChatHandler : IRequestHandler<EndChatCommand, bool>
	{
		private readonly IChatSessionStore _store;
		private readonly IAgentLoadTracker _tracker;        // <-- add

		public EndChatHandler(IChatSessionStore store, IAgentLoadTracker tracker) // <-- inject
		{
			_store = store;
			_tracker = tracker;
		}

		public async Task<bool> Handle(EndChatCommand request, CancellationToken ct)
		{
			var s = await _store.GetAsync(request.ChatId, ct);
			if (s is null) return false;

			var wasAssigned = s.AssignedAgentId;            // capture before mutating
			s.Status = SessionStatus.Ended;
			await _store.UpdateAsync(s, ct);

			if (wasAssigned is Guid aid)                    // decrement if it was assigned
				_tracker.Dec(aid);

			return true;
		}
	}
}