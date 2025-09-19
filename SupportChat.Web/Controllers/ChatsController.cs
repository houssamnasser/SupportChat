using MediatR;
using Microsoft.AspNetCore.Mvc;
using static SupportChat.Web.Contracts.WebContracts.ChatsContracts;
using SupportChat.Application.Features.Chats;
using AppSessionStore = SupportChat.Application.Abstractions.Persistence.IChatSessionStore;
using SupportChat.Application.Abstractions.Monitoring;
using SupportChat.Application.Abstractions.Queue;
using SupportChat.Domain.Entities;

namespace SupportChat.Web.Controllers
{
	[ApiController]
	[Route("api/[controller]")]
	public sealed class ChatsController : ControllerBase
	{
		private readonly IMediator _mediator;
		private readonly AppSessionStore _store;
		private readonly IChatQueue _queue;
		private readonly IAgentLoadTracker _tracker;

		public ChatsController(IMediator mediator, AppSessionStore store, IChatQueue queue, IAgentLoadTracker tracker)
		{
			_mediator = mediator;
			_store = store;
			_queue = queue;
			_tracker = tracker;
		}

		/// <summary>Create a chat session</summary>
		[HttpPost]
		public async Task<IActionResult> CreateAsync(CancellationToken ct)
		{
			try
			{
				var result = await _mediator.Send(new CreateChatCommand(), ct);
				var ahead = await _queue.PositionAheadAsync(result.ChatId, ct);
				return Ok(new CreateChatResponse(result.ChatId, result.Status, ahead));
			}
			catch (InvalidOperationException ex) when (ex.Message is "queue_full_or_overflow_full")
			{
				return StatusCode(StatusCodes.Status429TooManyRequests, new
				{
					error = "queue_full_or_overflow_full",
					message = "The queue is full (including overflow). Please try again later."
				});
			}
		}

		/// <summary>
		/// Heartbeat endpoint. Call every 1 second from the client while the chat widget is open.
		/// If no poll is received for ~3 seconds, the session becomes Inactive and frees agent capacity.
		/// </summary>
		[HttpPost("{id:guid}/poll")]
		[ProducesResponseType(typeof(PollResponse), StatusCodes.Status200OK)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		public async Task<IActionResult> PollAsync([FromRoute] Guid id, CancellationToken ct)
		{
			var ok = await _mediator.Send(new PollHeartbeatCommand(id), ct);
			if (!ok) return NotFound();
			return Ok(new PollResponse(true));
		}

		/// <summary>End a chat session</summary>
		[HttpPost("{id:guid}/end")]
		[ProducesResponseType(typeof(EndResponse), StatusCodes.Status200OK)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		public async Task<IActionResult> EndAsync([FromRoute] Guid id, CancellationToken ct)
		{
			var ended = await _mediator.Send(new EndChatCommand(id), ct);
			if (!ended) return NotFound();
			return Ok(new EndResponse(true));
		}

		/// <summary>get a chat session minimal details</summary>
		[HttpGet("{id:guid}")]
		public async Task<IActionResult> GetAsync([FromRoute] Guid id, CancellationToken ct)
		{
			var s = await _store.GetAsync(id, ct);
			if (s is null) return NotFound();

			// look up optional agent info from tracker snapshot (nice-to-have)
			var snapshot = _tracker.Snapshot(); // inject IAgentLoadTracker into controller ctor
			var agent = s.AssignedAgentId is Guid aid ? snapshot.FirstOrDefault(a => a.AgentId == aid) : null;

			// queue position (see Section 2)
			var ahead = await _queue.PositionAheadAsync(id, ct); // add method in RedisChatQueue

			var resp = new ChatStatusResponse(
				s.Id,
				s.Status.ToString(),
				new AssignedInfo(agent?.AgentId, agent?.Name, agent?.Level.ToString()),
				s.CreatedAt,
				s.LastPollAt,
				HeartbeatIntervalSeconds: 1,
				InactiveAfterSeconds: 3,
				QueueLengthAhead: ahead
			);
			return Ok(resp);
		}
	}
}
