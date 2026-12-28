using GymManagement.Application.Members;
using GymManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/members")]
public sealed class MembersController : ControllerBase
{
    private readonly IMemberService _memberService;

    public MembersController(IMemberService memberService)
    {
        _memberService = memberService;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] MemberListQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _memberService.ListAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _memberService.GetAsync(id, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MemberUpsertRequest request, CancellationToken cancellationToken)
    {
        var created = await _memberService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Member.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] MemberUpsertRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _memberService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _memberService.SetAccountStatusAsync(id, MemberAccountStatus.Inactive, cancellationToken));
    }

    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _memberService.SetAccountStatusAsync(id, MemberAccountStatus.Active, cancellationToken));
    }

    [HttpPost("{id:guid}/reset-pin")]
    public async Task<IActionResult> ResetPin(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _memberService.ResetPinAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/devices/{deviceId:guid}/revoke")]
    public async Task<IActionResult> RevokeDevice(Guid id, Guid deviceId, CancellationToken cancellationToken)
    {
        await _memberService.RevokeDeviceAsync(id, deviceId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/photo")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhoto(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { title = "A profile photo file is required." });
        }

        await using var stream = file.OpenReadStream();
        await _memberService.SavePhotoAsync(id, stream, file.ContentType, file.FileName, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/photo")]
    public async Task<IActionResult> GetPhoto(Guid id, CancellationToken cancellationToken)
    {
        var photo = await _memberService.GetPhotoAsync(id, cancellationToken);
        if (photo is null)
        {
            return NotFound();
        }

        return File(photo.Value.Content, photo.Value.ContentType);
    }
}
