using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Application.Abstractions;

namespace SupportChat.Web.Bootstrapper
{
	public sealed class AgentsBootstrapper(ILogger<AgentsBootstrapper> log, ITeamRuntime team, IAgentLoadTracker tracker)
		: IHostedService
	{
		public Task StartAsync(CancellationToken cancellationToken)
		{
			tracker.InitAgents(team.OnDutyAgents());
			return Task.CompletedTask;
		}
		public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
	}
}
