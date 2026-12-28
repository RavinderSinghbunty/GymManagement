using GymManagement.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet("api/v1/payments")]
    public async Task<IActionResult> List([FromQuery] PaymentListQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.ListAsync(query, cancellationToken));
    }

    [HttpGet("api/v1/payments/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetAsync(id, cancellationToken));
    }

    [HttpPost("api/v1/subscriptions/{subscriptionId:guid}/payments")]
    public async Task<IActionResult> Record(Guid subscriptionId, [FromBody] RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        var created = await _paymentService.RecordAsync(subscriptionId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("api/v1/members/{memberId:guid}/payments")]
    public async Task<IActionResult> ListForMember(Guid memberId, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetMemberSummaryAsync(memberId, cancellationToken));
    }

    [HttpGet("api/v1/subscriptions/{subscriptionId:guid}/payments")]
    public async Task<IActionResult> ListForSubscription(Guid subscriptionId, CancellationToken cancellationToken)
    {
        return Ok(new
        {
            summary = await _paymentService.GetSubscriptionSummaryAsync(subscriptionId, cancellationToken),
            payments = await _paymentService.ListForSubscriptionAsync(subscriptionId, cancellationToken)
        });
    }

    [HttpPost("api/v1/payments/{paymentId:guid}/refunds")]
    public async Task<IActionResult> Refund(Guid paymentId, [FromBody] RecordRefundRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.RecordRefundAsync(paymentId, request, cancellationToken));
    }

    [HttpGet("api/v1/payments/{paymentId:guid}/refunds")]
    public async Task<IActionResult> ListRefunds(Guid paymentId, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.ListRefundsAsync(paymentId, cancellationToken));
    }

    [HttpPost("api/v1/payments/{paymentId:guid}/reverse")]
    public async Task<IActionResult> Reverse(Guid paymentId, [FromBody] ReversePaymentRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.ReverseAsync(paymentId, request, cancellationToken));
    }

    [HttpGet("api/v1/payments/{paymentId:guid}/receipt")]
    public async Task<IActionResult> Receipt(Guid paymentId, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetReceiptAsync(paymentId, cancellationToken));
    }
}
