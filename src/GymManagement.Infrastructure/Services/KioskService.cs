using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Payments;
using GymManagement.Domain.Attendance;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GymManagement.Infrastructure.Services;

public sealed class KioskService : IKioskService
{
    private const int RecentEventCount = 10;
    private const string InvalidCodeMessage = "The activation code is incorrect, already used or expired. Ask an administrator for a new code.";

    private readonly GymDbContext _dbContext;
    private readonly ICurrentAdminAccessor _currentAdmin;
    private readonly ICurrentKioskAccessor _currentKiosk;
    private readonly ILogger<KioskService> _logger;

    public KioskService(
        GymDbContext dbContext,
        ICurrentAdminAccessor currentAdmin,
        ICurrentKioskAccessor currentKiosk,
        ILogger<KioskService> logger)
    {
        _dbContext = dbContext;
        _currentAdmin = currentAdmin;
        _currentKiosk = currentKiosk;
        _logger = logger;
    }

    public async Task<IReadOnlyList<KioskResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var kiosks = await _dbContext.AttendanceKiosks.AsNoTracking()
            .Include(x => x.Events.OrderByDescending(e => e.OccurredAtUtc).Take(RecentEventCount))
            .OrderBy(x => x.RevokedAtUtc != null)
            .ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return kiosks.Select(kiosk => new KioskResponse
        {
            Id = kiosk.Id,
            Name = kiosk.Name,
            Status = kiosk.GetStatus(now),
            CreatedAtUtc = kiosk.CreatedAtUtc,
            ActivatedAtUtc = kiosk.ActivatedAtUtc,
            LastSeenAtUtc = kiosk.LastSeenAtUtc,
            SessionExpiresAtUtc = kiosk.SessionExpiresAtUtc,
            RevokedAtUtc = kiosk.RevokedAtUtc,
            RecentEvents = kiosk.Events
                .OrderByDescending(x => x.OccurredAtUtc)
                .Select(x => new KioskEventResponse
                {
                    Type = x.Type,
                    OccurredAtUtc = x.OccurredAtUtc,
                    ActorUserName = x.ActorUserName
                })
                .ToArray()
        }).ToArray();
    }

    public async Task<KioskActivationCodeResponse> RegisterAsync(RegisterKioskRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 80)
        {
            throw new AppValidationException(
                "Enter a kiosk name of up to 80 characters.",
                new Dictionary<string, string[]> { ["name"] = ["Enter a kiosk name of up to 80 characters."] });
        }

        var kiosk = new AttendanceKiosk { Id = Guid.NewGuid(), Name = name, CreatedAtUtc = DateTime.UtcNow };
        _dbContext.AttendanceKiosks.Add(kiosk);
        AddAdminEvent(kiosk.Id, KioskEventType.Registered);
        var response = IssueCode(kiosk);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Kiosk {KioskId} was registered by {AdminUserId}.", kiosk.Id, _currentAdmin.UserId);
        return response;
    }

    public async Task<KioskActivationCodeResponse> IssueActivationCodeAsync(Guid id, CancellationToken cancellationToken)
    {
        var kiosk = await LoadAsync(id, cancellationToken);
        if (kiosk.RevokedAtUtc is not null)
        {
            throw new ConflictException("This kiosk was revoked. Register a new kiosk instead.");
        }

        var response = IssueCode(kiosk);
        AddAdminEvent(kiosk.Id, KioskEventType.ActivationCodeIssued);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This kiosk was changed at the same time. Refresh the page and try again.");
        }

        _logger.LogInformation("A new activation code was issued for kiosk {KioskId} by {AdminUserId}.", kiosk.Id, _currentAdmin.UserId);
        return response;
    }

    public async Task RevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        // Another change can win the race for this row. Revoking must still take effect, so read it again.
        for (var attempt = 1; ; attempt++)
        {
            var kiosk = await LoadAsync(id, cancellationToken);
            if (kiosk.RevokedAtUtc is not null)
            {
                return;
            }

            kiosk.Revoke(DateTime.UtcNow);
            AddAdminEvent(kiosk.Id, KioskEventType.Revoked);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("Kiosk {KioskId} was revoked by {AdminUserId}.", kiosk.Id, _currentAdmin.UserId);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                _dbContext.ChangeTracker.Clear();
            }
        }
    }

    public async Task<KioskActivationResult> ActivateAsync(ActivateKioskRequest request, CancellationToken cancellationToken)
    {
        if (!KioskActivationCode.TryNormalize(request.ActivationCode, out var code))
        {
            throw RejectActivation();
        }

        var codeHash = KioskActivationCode.Hash(code);
        var kiosk = await _dbContext.AttendanceKiosks.FirstOrDefaultAsync(x => x.ActivationCodeHash == codeHash, cancellationToken);
        var sessionToken = DeviceTokenHasher.CreateToken();
        var now = DateTime.UtcNow;
        if (kiosk is null || !kiosk.TryActivate(codeHash, DeviceTokenHasher.Hash(sessionToken), now))
        {
            throw RejectActivation();
        }

        _dbContext.AttendanceKioskEvents.Add(new AttendanceKioskEvent
        {
            Id = Guid.NewGuid(),
            KioskId = kiosk.Id,
            Type = KioskEventType.Activated,
            OccurredAtUtc = now
        });
        try
        {
            // ActivationCodeHash is a concurrency token, so only one of two simultaneous requests can use the code.
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw RejectActivation();
        }

        _logger.LogInformation("Kiosk {KioskId} was activated.", kiosk.Id);
        return new KioskActivationResult
        {
            KioskId = kiosk.Id,
            SessionToken = sessionToken,
            Session = MapSession(kiosk)
        };
    }

    public async Task<KioskSessionResponse> GetSessionAsync(CancellationToken cancellationToken)
    {
        var id = _currentKiosk.KioskId;
        var now = DateTime.UtcNow;
        var kiosk = await _dbContext.AttendanceKiosks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (kiosk is null || !kiosk.HasActiveSession(now))
        {
            throw new UnauthorizedAppException("Kiosk activation is required.");
        }

        var expiresAt = kiosk.ShouldRenewSession(now) ? now.Add(AttendanceKiosk.SessionLifetime) : kiosk.SessionExpiresAtUtc;
        // The session hash in the filter stops this from extending a session that was just revoked or replaced.
        await _dbContext.AttendanceKiosks
            .Where(x => x.Id == id && x.RevokedAtUtc == null && x.SessionTokenHash == kiosk.SessionTokenHash)
            .ExecuteUpdateAsync(
                x => x.SetProperty(k => k.LastSeenAtUtc, now).SetProperty(k => k.SessionExpiresAtUtc, expiresAt),
                cancellationToken);
        kiosk.SessionExpiresAtUtc = expiresAt;
        return MapSession(kiosk);
    }

    private async Task<AttendanceKiosk> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await _dbContext.AttendanceKiosks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
        ?? throw new NotFoundException("The kiosk was not found.");

    private static KioskActivationCodeResponse IssueCode(AttendanceKiosk kiosk)
    {
        var code = KioskActivationCode.Create();
        kiosk.IssueActivationCode(KioskActivationCode.Hash(code), DateTime.UtcNow);
        return new KioskActivationCodeResponse
        {
            KioskId = kiosk.Id,
            KioskName = kiosk.Name,
            ActivationCode = code,
            ExpiresAtUtc = kiosk.ActivationExpiresAtUtc!.Value
        };
    }

    private void AddAdminEvent(Guid kioskId, KioskEventType type) =>
        _dbContext.AttendanceKioskEvents.Add(new AttendanceKioskEvent
        {
            Id = Guid.NewGuid(),
            KioskId = kioskId,
            Type = type,
            OccurredAtUtc = DateTime.UtcNow,
            ActorUserId = _currentAdmin.UserId,
            ActorUserName = _currentAdmin.UserName
        });

    private UnauthorizedAppException RejectActivation()
    {
        _logger.LogWarning("A kiosk activation attempt was refused.");
        return new UnauthorizedAppException(InvalidCodeMessage);
    }

    private static KioskSessionResponse MapSession(AttendanceKiosk kiosk) => new()
    {
        KioskName = kiosk.Name,
        SessionExpiresAtUtc = kiosk.SessionExpiresAtUtc!.Value
    };
}
