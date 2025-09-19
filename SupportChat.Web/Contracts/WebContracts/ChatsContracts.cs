using System.Security.Cryptography.Xml;

namespace SupportChat.Web.Contracts.WebContracts
{
	public class ChatsContracts
	{
		public sealed record CreateChatResponse(Guid ChatId, string Status, long QueueLengthAhead);
		public sealed record PollResponse(bool Ok);
		public sealed record EndResponse(bool Ended);
		public sealed record ChatStatusResponse(
			Guid ChatId,
			string Status,
			AssignedInfo Assigned,
			DateTimeOffset CreatedAtUtc,
			DateTimeOffset LastPollAtUtc,
			int HeartbeatIntervalSeconds,
			int InactiveAfterSeconds,
			long QueueLengthAhead      // users ahead of this responseeee
		);
		public sealed record AssignedInfo(Guid? AgentId, string? AgentName, string? Seniority);

	}
}
