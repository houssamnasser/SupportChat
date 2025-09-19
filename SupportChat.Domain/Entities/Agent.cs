using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static SupportChat.Domain.Enums;

namespace SupportChat.Domain.Entities
{
	public sealed class Agent
	{
		public Guid Id { get; }
		public string Name { get; }
		public Seniority Level { get; }
		//public bool AcceptingNew { get; private set; } = true;
		public int MaxConcurrent { get; }

		public Agent(Guid id, string name, Seniority level)
		{
			Id = id;
			Name = name;
			Level = level;
			MaxConcurrent = level switch
			{
				Seniority.Junior or Seniority.OverflowJunior => (int)(10 * 0.4),
				Seniority.Mid => (int)(10 * 0.6),
				Seniority.Senior => (int)(10 * 0.8),
				Seniority.TeamLead => (int)(10 * 0.5),
				_ => 0
			};
			if (MaxConcurrent <= 0) throw new ArgumentOutOfRangeException(nameof(level));
		}

		//public void SetAcceptingNew(bool value) => AcceptingNew = value;
	}
}