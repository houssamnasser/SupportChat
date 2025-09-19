using FluentAssertions;
using SupportChat.Application.Features.Ops;
using SupportChat.Tests.TestFakes;

namespace SupportChat.Tests.Workers
{
	public class GetTeamLoadHandlerTests
	{
		[Fact]
		public async Task Aggregates_summary_and_byLevel_from_tracker_snapshot()
		{
			var team = new TestTeamRuntime();
			var queue = new InMemoryChatQueue();
			var tracker = new InMemoryAgentLoadTracker();
			tracker.InitAgents(team.OnDutyAgents());

			// simulate loads: Jr=3/4, Mid1=2/6, Mid2=0/6, TL=1/5
			var ids = tracker.Snapshot().ToDictionary(a => a.Name, a => a.AgentId);
			tracker.Inc(ids["Jr-1"]); tracker.Inc(ids["Jr-1"]); tracker.Inc(ids["Jr-1"]);
			tracker.Inc(ids["Mid-1"]); tracker.Inc(ids["Mid-1"]);
			tracker.Inc(ids["TL-1"]);

			var handler = new GetTeamLoadHandler(team, queue, tracker);
			var resp = await handler.Handle(new GetTeamLoadQuery(), CancellationToken.None);

			resp.Summary.AgentsTotal.Should().Be(4);
			resp.Summary.SlotsBusy.Should().Be(6);
			resp.Summary.SlotsMax.Should().Be(team.BaseCapacity());
			resp.BySeniority.First(x => x.Level.ToString() == "Junior").SlotsBusy.Should().Be(3);
			resp.Agents.First(a => a.Name == "Jr-1").CanAcceptNow.Should().BeTrue(); // 3 < 4
		}
	}
}
