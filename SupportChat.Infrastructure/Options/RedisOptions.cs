namespace SupportChat.Infrastructure.Options
{
	//public class RedisOptions
	//{
	//	public string ConnectionString { get; init; } = "localhost:6379";
	//	public QueueOptions Queue { get; init; } = new();
	//	public sealed class QueueOptions
	//	{
	//		public string TeamName { get; init; } = "teamA";
	//		public string StreamKey { get; init; } = "chat:queue:teamA";
	//		public string Group { get; init; } = "assigner";
	//		public string Consumer { get; init; } = "worker-1";
	//	}

	public class RedisOptions
	{
		public string ConnectionString { get; init; } = "localhost:6379";
		public QueueOptions Queue { get; init; } = new();
		public sealed class QueueOptions
		{
			public string TeamName { get; init; } = "teamA";
			public string StreamKey { get; init; } = "chat:queue:teamA";
			public string Group { get; init; } = "assigner";
			public string Consumer { get; init; } = "worker-1";
		}
	}
}
