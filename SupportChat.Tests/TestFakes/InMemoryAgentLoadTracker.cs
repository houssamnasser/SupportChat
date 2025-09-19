using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Domain.Entities;
using System;
using System.Collections.Concurrent;
using static SupportChat.Domain.Enums;
using AppAgentLoad = SupportChat.Application.Abstractions.Monitoring.AgentLoad;

namespace SupportChat.Tests.TestFakes
{
	public sealed record AgentLoad(Guid AgentId, string Name, Seniority Level, int Assigned, int MaxConcurrent);

	public sealed class InMemoryAgentLoadTracker : IAgentLoadTracker
	{
		private readonly ConcurrentDictionary<Guid, AppAgentLoad> _agents = new();

		public void InitAgents(IEnumerable<Agent> agents)
		{
			foreach (var a in agents)
				_agents.TryAdd(a.Id, new AppAgentLoad(a.Id, a.Name, a.Level, 0, a.MaxConcurrent));
		}

		public void Inc(Guid agentId) =>
			_agents.AddOrUpdate(agentId,
				_ => throw new InvalidOperationException("Agent not initialized"),
				(_, old) => old with { Assigned = old.Assigned + 1 });

		public void Dec(Guid agentId) =>
			_agents.AddOrUpdate(agentId,
				_ => throw new InvalidOperationException("Agent not initialized"),
				(_, old) => old with { Assigned = Math.Max(0, old.Assigned - 1) });

		public IReadOnlyList<AppAgentLoad> Snapshot() =>
			_agents.Values.OrderBy(a => a.Level).ThenBy(a => a.Name).ToList();

		public int TotalAssigned() => _agents.Values.Sum(a => a.Assigned);
	}
}
