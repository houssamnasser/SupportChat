using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SupportChat.Domain.Entities;
using SupportChat.Tests.TestFakes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static SupportChat.Domain.Enums;

namespace SupportChat.Tests.Workers
{
	public class HeartbeatMonitorTests
	{
		[Fact]
		public async Task Marks_inactive_and_decrements_capacity_after_timeout()
		{
			var log = new NullLogger<HeartbeatMonitor>();
			var store = new InMemorySessionStore();
			var tracker = new InMemoryAgentLoadTracker();
			var team = new TestTeamRuntime();
			var clock = new FakeTimeProvider();

			tracker.InitAgents(team.OnDutyAgents());

			// pick the junior agent
			var jrId = team.OnDutyAgents().Single(a => a.Level == Seniority.Junior).Id;

			// Create an ASSIGNED session (not Queued) and make it "old" enough to time out
			var s = new ChatSession
			{
				Id = Guid.NewGuid(),
				CreatedAt = clock.UtcNow,
				LastPollAt = clock.UtcNow,      // we'll advance the clock below
				Status = SessionStatus.Assigned,
				AssignedAgentId = jrId
			};
			await store.CreateAsync(s, CancellationToken.None);

			// reflect capacity usage in tracker
			tracker.Inc(jrId);

			// advance time beyond the heartbeat timeout (3s)
			clock.Advance(TimeSpan.FromSeconds(4));

			var monitor = new HeartbeatMonitor(log, store, clock, tracker);

			using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
			var run = monitor.StartAsync(cts.Token);
			await Task.Delay(120);
			cts.Cancel();
			try { await run; } catch { /* ignore */ }

			var saved = await store.GetAsync(s.Id, CancellationToken.None);
			saved!.Status.Should().Be(SessionStatus.Inactive);

			var jr = tracker.Snapshot().Single(a => a.Name == "Jr-1");
			jr.Assigned.Should().Be(0); // capacity freed
		}
	}
}
