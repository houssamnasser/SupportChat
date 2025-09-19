using SupportChat.Application.Abstractions.Clock;

namespace SupportChat.Tests.TestFakes
{
	public sealed class FakeTimeProvider : ITimeProvider
	{
		public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UtcNow;

		public void Advance(TimeSpan delta) => UtcNow = UtcNow.Add(delta);
		public void Set(DateTimeOffset value) => UtcNow = value;
	}
}
