using GymManagement.API.Filters;
using GymManagement.Application.Engagement;
using GymManagement.Application.MemberPortal;
using GymManagement.Application.Payments;
using GymManagement.Application.Workouts;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Route("api/v1/member-portal")]
public sealed class MemberPortalController : ControllerBase
{
    private readonly IMemberPortalService _memberPortalService;
    private readonly IEngagementService _engagementService;
    private readonly IWorkoutAssignmentService _workoutAssignmentService;
    private readonly IAntiforgery _antiforgery;

    public MemberPortalController(
        IMemberPortalService memberPortalService,
        IEngagementService engagementService,
        IWorkoutAssignmentService workoutAssignmentService,
        IAntiforgery antiforgery)
    {
        _memberPortalService = memberPortalService;
        _engagementService = engagementService;
        _workoutAssignmentService = workoutAssignmentService;
        _antiforgery = antiforgery;
    }

    [HttpGet("csrf")]
    [AllowAnonymous]
    [ProducesResponseType<MemberPortalCsrfResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Csrf()
    {
        DisableCaching();
        var deviceAuth = await HttpContext.AuthenticateAsync(MemberDeviceAuthenticationDefaults.Scheme);
        if (deviceAuth.Succeeded && deviceAuth.Principal is not null)
        {
            HttpContext.User = deviceAuth.Principal;
        }

        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new MemberPortalCsrfResponse { Token = tokens.RequestToken ?? string.Empty });
    }

    [HttpGet("dashboard")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberPortalDashboardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetDashboardAsync(cancellationToken));
    }

    [HttpGet("profile")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberPortalProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetProfileAsync(cancellationToken));
    }

    [HttpPut("profile")]
    [Authorize(Policy = "MemberDevice")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<MemberPortalProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProfile([FromBody] MemberPortalProfileUpdateRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.UpdateProfileAsync(request, cancellationToken));
    }

    [HttpGet("membership")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberPortalMembershipResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Membership(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetMembershipAsync(cancellationToken));
    }

    [HttpGet("payments")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberPortalPaymentsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Payments(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetPaymentsAsync(cancellationToken));
    }

    [HttpGet("payments/{paymentId:guid}/receipt")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<PaymentReceiptResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Receipt(Guid paymentId, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetReceiptAsync(paymentId, cancellationToken));
    }

    [HttpGet("attendance")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberPortalAttendanceResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Attendance([FromQuery] MemberPortalAttendanceQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetAttendanceAsync(query, cancellationToken));
    }

    [HttpGet("attendance/calendar")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberCalendarResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AttendanceCalendar([FromQuery] MemberCalendarQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _engagementService.GetMemberCalendarAsync(query, cancellationToken));
    }

    [HttpGet("engagement")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberEngagementSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Engagement(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _engagementService.GetMemberSummaryAsync(cancellationToken));
    }

    [HttpGet("engagement/goal")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberGoalProgressResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> EngagementGoal([FromQuery] MemberCalendarQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _engagementService.GetMemberGoalAsync(query, cancellationToken));
    }

    [HttpGet("engagement/achievements")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberAchievementsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Achievements(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _engagementService.GetMemberAchievementsAsync(cancellationToken));
    }

    [HttpGet("workout-plan")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberAssignedWorkoutResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> WorkoutPlan(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutAssignmentService.GetCurrentForAuthenticatedMemberAsync(cancellationToken));
    }

    [HttpGet("devices")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<IReadOnlyList<MemberPortalDeviceResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Devices(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _memberPortalService.GetDevicesAsync(cancellationToken));
    }

    [HttpPost("devices/{deviceId:guid}/revoke")]
    [Authorize(Policy = "MemberDevice")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeDevice(Guid deviceId, CancellationToken cancellationToken)
    {
        DisableCaching();
        await _memberPortalService.RevokeDeviceAsync(deviceId, cancellationToken);
        return NoContent();
    }

    private void DisableCaching()
    {
        Response.Headers.CacheControl = "no-store";
    }
}
