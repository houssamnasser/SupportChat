using MediatR;
using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Application.Abstractions.Queue;
using SupportChat.Application.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static SupportChat.Domain.Enums;

namespace SupportChat.Application.Features.Ops
{
	public sealed record TeamSummary(
		int AgentsTotal,
		int AgentsBusy,
		int AgentsAvailable,
		int SlotsBusy,
		int SlotsAvailable,
		int SlotsMax
	);

	public sealed record TeamLoadResponse(
		string Team,
		bool OverflowActive,
		int BaseCapacity,
		int EffectiveCapacity,
		int MaxQueue,
		long CurrentQueueLength,
		TeamSummary Summary,
		IReadOnlyList<SeniorityLoad> BySeniority,
		IReadOnlyList<AgentLoadDto> Agents   // dto
	);

	public sealed record SeniorityLoad(
		Seniority Level,
		int Agents,             // total agents in this seniority
		int AgentsBusy,         // agents with Assigned > 0
		int AgentsAvailable,    // agents with acceptingNew && Assigned < MaxConcurrent
		int SlotsBusy,          // sum(Assigned)
		int SlotsAvailable,     // sum(MaxConcurrent - Assigned)
		int SlotsMax            // sum(MaxConcurrent)
	);

	public sealed record GetTeamLoadQuery() : IRequest<TeamLoadResponse>;

	public sealed class GetTeamLoadHandler(
		ITeamRuntime team,
		IChatQueue queue,
		IAgentLoadTracker tracker
	) : IRequestHandler<GetTeamLoadQuery, TeamLoadResponse>
	{
		public async Task<TeamLoadResponse> Handle(GetTeamLoadQuery request, CancellationToken ct)
		{
			var agents = team.OnDutyAgents();
			var baseCap = team.BaseCapacity();
			var effCap = team.EffectiveCapacity();
			var maxQ = Domain.Services.Capacity.MaxQueue(effCap);
			var qLen = await queue.LengthAsync(ct);

			var snapshot = tracker.Snapshot(); // single source of truth

			// snapshot -> view models with CanAcceptNow
			var agentsOut = snapshot.Select(a => new AgentLoadDto(
				a.AgentId,
				a.Name,
				a.Level,
				a.Assigned,
				a.MaxConcurrent,
				a.Assigned < a.MaxConcurrent
			)).ToList();

			// summary strictly from agentsOut
			var summary = new TeamSummary(
				AgentsTotal: agentsOut.Count,
				AgentsBusy: agentsOut.Count(a => a.Assigned > 0),
				AgentsAvailable: agentsOut.Count(a => a.CanAcceptNow),
				SlotsBusy: agentsOut.Sum(a => a.Assigned),
				SlotsAvailable: agentsOut.Sum(a => a.MaxConcurrent - a.Assigned),
				SlotsMax: agentsOut.Sum(a => a.MaxConcurrent)
			);

			// by-seniority strictly from agentsOut
			var byLevel = agentsOut
				.GroupBy(a => a.Level)
				.Select(g => new SeniorityLoad(
					Level: g.Key,
					Agents: g.Count(),
					AgentsBusy: g.Count(x => x.Assigned > 0),
					AgentsAvailable: g.Count(x => x.CanAcceptNow),
					SlotsBusy: g.Sum(x => x.Assigned),
					SlotsAvailable: g.Sum(x => x.MaxConcurrent - x.Assigned),
					SlotsMax: g.Sum(x => x.MaxConcurrent)
				))
				.OrderBy(x => x.Level)
				.ToList();

			return new TeamLoadResponse(
				team.TeamName,
				team.OverflowActive,
				baseCap,
				effCap,
				maxQ,
				qLen,          // ZSET length
				summary,
				byLevel,
				agentsOut
			);
		}
	}
}
