using MediatR;
using Microsoft.AspNetCore.Mvc;
using static SupportChat.Web.Contracts.WebContracts.ChatsContracts;
using SupportChat.Application.Features.Chats;
using AppSessionStore = SupportChat.Application.Abstractions.Persistence.IChatSessionStore;
using SupportChat.Application.Features.Ops;

namespace SupportChat.Web.Controllers
{
	[ApiController]
	[Route("api/[controller]")]
	public sealed class OpsController : ControllerBase
	{
		private readonly IMediator _mediator;
		public OpsController(IMediator mediator) => _mediator = mediator;

		/// <summary>Team load & agents snapshot</summary>
		[HttpGet("team")]
		[ProducesResponseType(typeof(TeamLoadResponse), StatusCodes.Status200OK)]
		public async Task<IActionResult> GetTeamAsync(CancellationToken ct)
		{
			var res = await _mediator.Send(new GetTeamLoadQuery(), ct);
			return Ok(res);
		}
	}
}
