using static SupportChat.Domain.Enums;

namespace SupportChat.Domain.Entities
{
	public sealed class ChatSession
	{
		public Guid Id { get; init; }
		public DateTimeOffset CreatedAt { get; init; }
		public DateTimeOffset LastPollAt { get; set; }
		public SessionStatus Status { get; set; }
		public Guid? AssignedAgentId { get; set; }

		public static ChatSession NewNow(DateTimeOffset now) => new()
		{
			Id = Guid.NewGuid(),
			CreatedAt = now,
			LastPollAt = now,
			Status = SessionStatus.Queued
		};
	}
}
