using GymManagement.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public ReportsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet("collections")]
    [ProducesResponseType<CollectionReportResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Collections([FromQuery] CollectionReportQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetCollectionReportAsync(query, cancellationToken));
    }

    [HttpGet("outstanding-balances")]
    [ProducesResponseType<IReadOnlyList<OutstandingBalanceResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> OutstandingBalances(CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetOutstandingBalancesAsync(cancellationToken));
    }
}
