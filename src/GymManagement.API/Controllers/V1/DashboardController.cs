using GymManagement.Application.Dashboard;
using GymManagement.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;
    private readonly IPaymentService _paymentService;

    public DashboardController(IDashboardService dashboardService, IPaymentService paymentService)
    {
        _dashboardService = dashboardService;
        _paymentService = paymentService;
    }

    [HttpGet("membership-summary")]
    [ProducesResponseType<MembershipSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MembershipSummary(CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetMembershipSummaryAsync(cancellationToken));
    }

    [HttpGet("financial-summary")]
    [ProducesResponseType<FinancialSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> FinancialSummary(CancellationToken cancellationToken)
    {
        return Ok(await _paymentService.GetFinancialSummaryAsync(cancellationToken));
    }
}
