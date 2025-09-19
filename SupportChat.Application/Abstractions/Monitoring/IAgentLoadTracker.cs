using SupportChat.Domain.Entities;
using static SupportChat.Domain.Enums;

namespace SupportChat.Application.Abstractions.Monitoring
{
	public sealed record AgentLoad(Guid AgentId, string Name, Seniority Level, int Assigned, int MaxConcurrent);

	public interface IAgentLoadTracker
	{
		// Called by workers
		void InitAgents(IEnumerable<Agent> agents);
		//void SetAccepting(Guid agentId, bool accepting);
		void Inc(Guid agentId);
		void Dec(Guid agentId);
		IReadOnlyList<AgentLoad> Snapshot();
		int TotalAssigned();
	}
}
