using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static SupportChat.Domain.Enums;

namespace SupportChat.Application.Features.Ops
{
	public sealed record AgentLoadDto(
		Guid AgentId,
		string Name,
		Seniority Level,
		int Assigned,
		int MaxConcurrent,
		bool CanAcceptNow
	);
}
