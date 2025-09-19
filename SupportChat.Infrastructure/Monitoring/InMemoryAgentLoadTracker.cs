using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Domain.Entities;
using System.Collections.Concurrent;

namespace SupportChat.Infrastructure.Monitoring
{
	public sealed class InMemoryAgentLoadTracker : IAgentLoadTracker
	{
		private readonly ConcurrentDictionary<Guid, AgentLoad> _agents = new();

		public void InitAgents(IEnumerable<Agent> agents)
		{
			foreach (var a in agents)
			{
				_agents.TryAdd(a.Id, new AgentLoad(
					a.Id,
					a.Name,
					a.Level,
					0,              // Assigned
					a.MaxConcurrent // MaxConcurrent
				));
			}
		}

		//public void SetAccepting(Guid agentId, bool accepting)
		//{
		//	_agents.AddOrUpdate(agentId,
		//		_ => throw new InvalidOperationException("Agent not initialized"),
		//		(_, old) => old with { AcceptingNew = accepting });
		//}

		public void Inc(Guid agentId)
		{
			_agents.AddOrUpdate(agentId,
				_ => throw new InvalidOperationException("Agent not initialized"),
				(_, old) => old with { Assigned = old.Assigned + 1 });
		}

		public void Dec(Guid agentId)
		{
			_agents.AddOrUpdate(agentId,
				_ => throw new InvalidOperationException("Agent not initialized"),
				(_, old) => old with { Assigned = Math.Max(0, old.Assigned - 1) });
		}

		public IReadOnlyList<AgentLoad> Snapshot() => _agents.Values.OrderBy(a => a.Level).ThenBy(a => a.Name).ToList();

		public int TotalAssigned() => _agents.Values.Sum(a => a.Assigned);
	}
}
