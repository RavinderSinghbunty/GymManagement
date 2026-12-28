using GymManagement.Application.Attendance;
using GymManagement.Domain.Attendance;
using GymManagement.Domain.Entities;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GymManagement.Infrastructure.Services;

/// <summary>
/// The database holds only a hash, so the server cannot show a QR code again by itself.
/// The member's phone keeps the code in an HTTP-only cookie and presents it when the QR page opens.
/// </summary>
public sealed class MemberQrService : IMemberQrService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;
    private readonly ILogger<MemberQrService> _logger;

    public MemberQrService(GymDbContext dbContext, ICurrentMemberDeviceAccessor currentDevice, ILogger<MemberQrService> logger)
    {
        _dbContext = dbContext;
        _currentDevice = currentDevice;
        _logger = logger;
    }

    public async Task<MemberQrResponse> GetAsync(string? phoneCode, CancellationToken cancellationToken)
    {
        var active = await FindActiveAsync(cancellationToken);
        return await DescribeAsync(active, phoneCode, cancellationToken);
    }

    public Task<MemberQrResponse> GenerateAsync(string? phoneCode, CancellationToken cancellationToken) =>
        _dbContext.ExecuteMemberLockedAsync(_currentDevice.MemberId, async () =>
        {
            var active = await FindActiveAsync(cancellationToken);
            return active is null
                ? await CreateAsync(cancellationToken)
                : await DescribeAsync(active, phoneCode, cancellationToken);
        }, cancellationToken);

    public Task<MemberQrResponse> RegenerateAsync(CancellationToken cancellationToken) =>
        _dbContext.ExecuteMemberLockedAsync(_currentDevice.MemberId, async () =>
        {
            await _dbContext.RevokeQrCredentialAsync(_currentDevice.MemberId, cancellationToken);
            // Saved before the insert so the one-active-code index never sees two active rows.
            await _dbContext.SaveChangesAsync(cancellationToken);
            return await CreateAsync(cancellationToken);
        }, cancellationToken);

    private async Task<MemberQrResponse> CreateAsync(CancellationToken cancellationToken)
    {
        var code = MemberQrCode.Create();
        var credential = new MemberQrCredential
        {
            Id = Guid.NewGuid(),
            MemberId = _currentDevice.MemberId,
            TokenHash = MemberQrCode.Hash(code),
            CreatedAtUtc = DateTime.UtcNow
        };
        _dbContext.MemberQrCredentials.Add(credential);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("QR credential {CredentialId} was created for member {MemberId}.", credential.Id, credential.MemberId);
        return await DescribeAsync(credential, code, cancellationToken);
    }

    private Task<MemberQrCredential?> FindActiveAsync(CancellationToken cancellationToken) =>
        _dbContext.MemberQrCredentials.AsNoTracking()
            .FirstOrDefaultAsync(x => x.MemberId == _currentDevice.MemberId && x.RevokedAtUtc == null, cancellationToken);

    private async Task<MemberQrResponse> DescribeAsync(MemberQrCredential? active, string? phoneCode, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking()
            .Where(x => x.Id == _currentDevice.MemberId)
            .Select(x => new { x.FullName, x.MemberCode })
            .FirstAsync(cancellationToken);
        var isOnThisPhone = active is not null &&
            MemberQrCode.TryParse(phoneCode, out var code) &&
            MemberQrCode.Hash(code) == active.TokenHash;

        return new MemberQrResponse
        {
            Status = active is null ? MemberQrStatus.None : isOnThisPhone ? MemberQrStatus.Ready : MemberQrStatus.OnAnotherPhone,
            MemberName = member.FullName,
            MemberCode = member.MemberCode,
            QrContent = isOnThisPhone ? phoneCode : null,
            CreatedAtUtc = active?.CreatedAtUtc
        };
    }
}
