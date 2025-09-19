using SupportChat.Domain.Entities;

namespace SupportChat.Application.Abstractions
{
	public interface ITeamRuntime
	{
		string TeamName { get; }
		IReadOnlyList<Agent> OnDutyAgents();
		int BaseCapacity();     // sum(MaxConcurrent)
		bool IsOfficeHours(DateTimeOffset utcNow);

		// overflow toggling is orchestrated at runtime (background service)
		bool OverflowActive { get; }
		void SetOverflowActive(bool active);

		int EffectiveCapacity() => BaseCapacity() + (OverflowActive ? 24 : 0); // 6 juniors x (10*0.4)
	}
}
