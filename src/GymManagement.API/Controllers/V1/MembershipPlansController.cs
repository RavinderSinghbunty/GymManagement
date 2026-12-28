using GymManagement.Application.Common;
using GymManagement.Application.MembershipPlans;
using GymManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/membership-plans")]
public sealed class MembershipPlansController : ControllerBase
{
    private readonly IMembershipPlanService _planService;

    public MembershipPlansController(IMembershipPlanService planService)
    {
        _planService = planService;
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<MembershipPlanResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] MembershipPlanListQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _planService.ListAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MembershipPlanResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _planService.GetAsync(id, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType<MembershipPlanResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] MembershipPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        var created = await _planService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<MembershipPlanResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] MembershipPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _planService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<MembershipPlanResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _planService.SetStatusAsync(id, MembershipPlanStatus.Active, cancellationToken));
    }

    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<MembershipPlanResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _planService.SetStatusAsync(id, MembershipPlanStatus.Inactive, cancellationToken));
    }
}
