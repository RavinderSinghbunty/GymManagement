using GymManagement.Application.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
public sealed class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _subscriptionService;

    public SubscriptionsController(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    [HttpGet("api/v1/members/{memberId:guid}/subscriptions")]
    [ProducesResponseType<MemberSubscriptionHistoryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListForMember(Guid memberId, CancellationToken cancellationToken)
    {
        return Ok(await _subscriptionService.ListForMemberAsync(memberId, cancellationToken));
    }

    [HttpPost("api/v1/members/{memberId:guid}/subscriptions")]
    [ProducesResponseType<MemberSubscriptionResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Assign(Guid memberId, [FromBody] AssignSubscriptionRequest request, CancellationToken cancellationToken)
    {
        var created = await _subscriptionService.AssignAsync(memberId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("api/v1/subscriptions/{id:guid}")]
    [ProducesResponseType<MemberSubscriptionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _subscriptionService.GetAsync(id, cancellationToken));
    }

    [HttpPost("api/v1/subscriptions/{id:guid}/renew")]
    [ProducesResponseType<MemberSubscriptionResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Renew(Guid id, [FromBody] RenewSubscriptionRequest request, CancellationToken cancellationToken)
    {
        var created = await _subscriptionService.RenewAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("api/v1/subscriptions/{id:guid}/cancel")]
    [ProducesResponseType<MemberSubscriptionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _subscriptionService.CancelAsync(id, cancellationToken));
    }
}
