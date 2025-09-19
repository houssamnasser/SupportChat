using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SupportChat.Application.Abstractions.Clock
{
	public interface ITimeProvider
	{
		DateTimeOffset UtcNow { get; }
	}
}
