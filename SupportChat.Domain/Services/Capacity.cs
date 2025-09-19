using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SupportChat.Domain.Services
{
	public static class Capacity
	{
		// initial capacity => sum of theMaxConcurrent for availabl agents
		public static int MaxQueue(int effectiveCapacity) =>
			(int)Math.Floor(effectiveCapacity * 1.5);
	}
}
