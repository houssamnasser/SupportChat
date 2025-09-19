using FluentValidation;
using MediatR;
using SupportChat.Application.Abstractions;
using SupportChat.Application.Abstractions.Clock;
using SupportChat.Application.Abstractions.Persistence;
using SupportChat.Application.Abstractions.Queue;
using SupportChat.Domain.Entities;
using SupportChat.Domain.Services;

namespace SupportChat.Application.Features.Chats
{
	public sealed record CreateChatCommand() : IRequest<CreateChatResult>;

	public sealed record CreateChatResult(Guid ChatId, string Status);

	public sealed class CreateChatValidator : AbstractValidator<CreateChatCommand> { }

	public sealed class CreateChatHandler(
		ITimeProvider clock,
		IChatSessionStore store,
		IChatQueue queue,
		ITeamRuntime team
	) : IRequestHandler<CreateChatCommand, CreateChatResult>
	{
		public async Task<CreateChatResult> Handle(CreateChatCommand request, CancellationToken ct)
		{
			var now = clock.UtcNow;
			var session = ChatSession.NewNow(now);

			// capacity & queue gate
			var maxQueue = Capacity.MaxQueue(team.EffectiveCapacity());
			var queued = await queue.LengthAsync(ct);

			if (queued >= maxQueue)
			{
				// try overflow if office hours
				if (team.IsOfficeHours(now) && !team.OverflowActive)
				{
					team.SetOverflowActive(true);
					maxQueue = Capacity.MaxQueue(team.EffectiveCapacity());
				}
				// re-check after potential overflow
				if (await queue.LengthAsync(ct) >= maxQueue)
					throw new InvalidOperationException("queue_full_or_overflow_full");
			}

			await store.CreateAsync(session, ct);
			await queue.EnqueueAsync(session.Id, ct);

			return new CreateChatResult(session.Id, session.Status.ToString());
		}
	}
}
