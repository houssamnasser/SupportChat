using Microsoft.Extensions.Logging.Abstractions;
using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Application.Abstractions.Queue;
using SupportChat.Application.Abstractions;
using SupportChat.Domain.Entities;
using SupportChat.Tests.TestFakes;
using SupportChat.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Session;
using FluentAssertions;

namespace SupportChat.Tests.Workers
{
	public class AssignmentWorkerTests
	{
		private static (AssignmentWorker worker, IChatQueue queue, IChatSessionStore store, IAgentLoadTracker tracker, ITeamRuntime team, FakeTimeProvider clock)
			BuildSystem()
		{
			var log = new NullLogger<AssignmentWorker>();
			var queue = new InMemoryChatQueue();
			var store = new InMemorySessionStore(); // implements ISessionStore (test fake)
			var tracker = new InMemoryAgentLoadTracker();
			var team = new TestTeamRuntime();
			var clock = new FakeTimeProvider();

			var worker = new AssignmentWorker(log, queue, store, team, clock, tracker);
			return (worker, queue, store, tracker, team, clock);
		}

		[Fact]
		public async Task Assigns_in_seniority_order_and_respects_maxConcurrent()
		{
			var (worker, queue, store, tracker, team, clock) = BuildSystem();

			// seed 7 chats (Jr max 4 -> remaining should go to Mid)
			var ids = new List<Guid>();
			for (int i = 0; i < 7; i++)
			{
				var s = ChatSession.NewNow(clock.UtcNow); // Status = Queued by default
				ids.Add(s.Id);
				await store.CreateAsync(s, CancellationToken.None);
				await queue.EnqueueAsync(s.Id, CancellationToken.None);
			}

			// run worker loop a few ticks
			using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
			var run = worker.StartAsync(cts.Token);
			await Task.Delay(150);
			cts.Cancel();
			try { await run; } catch { /* ignore stop */ }

			// snapshot
			var snap = tracker.Snapshot();

			var jr = snap.Single(a => a.Name == "Jr-1");
			var mid1 = snap.Single(a => a.Name == "Mid-1");
			var mid2 = snap.Single(a => a.Name == "Mid-2");
			var tl = snap.Single(a => a.Name == "TL-1");

			jr.Assigned.Should().Be(4);         // filled first
			(mid1.Assigned + mid2.Assigned + tl.Assigned).Should().Be(3);
			(jr.MaxConcurrent + mid1.MaxConcurrent + mid2.MaxConcurrent + tl.MaxConcurrent)
				.Should().Be(team.BaseCapacity());

			// visible queue emptied after assignment commits
			var qlen = await queue.LengthAsync(CancellationToken.None);
			qlen.Should().Be(0);
		}
	}
}
