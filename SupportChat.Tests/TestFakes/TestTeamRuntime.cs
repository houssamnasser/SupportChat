using SupportChat.Application.Abstractions;
using SupportChat.Domain.Entities;
using static SupportChat.Domain.Enums;

namespace SupportChat.Tests.TestFakes
{
	public sealed class TestTeamRuntime : ITeamRuntime
	{
		private readonly List<Agent> _agents;
		private bool _overflow;

		public TestTeamRuntime()
		{
			_agents = new()
		{
			new Agent(Guid.Parse("11111111-1111-1111-1111-111111111111"), "TL-1",  Seniority.TeamLead),
			new Agent(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Mid-1", Seniority.Mid),
			new Agent(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Mid-2", Seniority.Mid),
			new Agent(Guid.Parse("44444444-4444-4444-4444-444444444444"), "Jr-1",  Seniority.Junior),
		};
		}

		public string TeamName => "TeamA";
		public IReadOnlyList<Agent> OnDutyAgents() => _agents;
		public int BaseCapacity() => _agents.Sum(a => a.MaxConcurrent);
		public int EffectiveCapacity() => BaseCapacity() + (_overflow ? 0 : 0);
		public bool OverflowActive => _overflow;
		public void SetOverflowActive(bool active) => _overflow = active;
		public bool IsOfficeHours(DateTimeOffset utcNow) => true;
	}
}
