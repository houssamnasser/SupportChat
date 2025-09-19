using SupportChat.Application.Abstractions;
using SupportChat.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static SupportChat.Domain.Enums;

namespace SupportChat.Infrastructure.Teams
{
	public sealed class StaticTeamRuntime : ITeamRuntime
	{
		private readonly List<Agent> _onDuty;
		private volatile bool _overflowActive;

		public StaticTeamRuntime()
		{
			// Construct once: stable IDs & composition
			_onDuty = new()
		{
			new Agent(Guid.Parse("11111111-1111-1111-1111-111111111111"), "TL-1",  Seniority.TeamLead),
			new Agent(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Mid-1", Seniority.Mid),
			new Agent(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Mid-2", Seniority.Mid),
			new Agent(Guid.Parse("44444444-4444-4444-4444-444444444444"), "Jr-1",  Seniority.Junior),
		};
		}

		public string TeamName => "TeamA";
		public IReadOnlyList<Agent> OnDutyAgents() => _onDuty;
		public int BaseCapacity() => _onDuty.Sum(a => a.MaxConcurrent);
		public bool OverflowActive => _overflowActive;
		public void SetOverflowActive(bool active) => _overflowActive = active;

		public bool IsOfficeHours(DateTimeOffset utcNow)
		{
			var muscat = TimeZoneInfo.FindSystemTimeZoneById("Asia/Muscat");
			var local = TimeZoneInfo.ConvertTime(utcNow, muscat);
			var start = local.Date.AddHours(8);
			var end = local.Date.AddHours(20);
			return local >= start && local < end;
		}
	}
}
