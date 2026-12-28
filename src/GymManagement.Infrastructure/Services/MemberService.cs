using GymManagement.Application.Common;
using GymManagement.Application.Members;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Members;
using GymManagement.Infrastructure.Identity;
using GymManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class MemberService : IMemberService
{
    private readonly GymDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly PinHasher _pinHasher;
    private readonly MemberPhotoStore _photoStore;

    public MemberService(
        GymDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        PinHasher pinHasher,
        MemberPhotoStore photoStore)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _pinHasher = pinHasher;
        _photoStore = photoStore;
    }

    public async Task<PagedResult<MemberListItemResponse>> ListAsync(MemberListQuery query, CancellationToken cancellationToken)
    {
        MemberValidator.ValidateQuery(query);

        var members = _dbContext.Members.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var mobile = MobileNumber.Normalize(search);
            members = members.Where(x =>
                x.FullName.Contains(search) ||
                x.MemberCode.Contains(search) ||
                x.MobileNumber.Contains(mobile.Length > 0 ? mobile : search));
        }

        if (query.AccountStatus.HasValue)
        {
            members = members.Where(x => x.AccountStatus == query.AccountStatus.Value);
        }

        var totalCount = await members.CountAsync(cancellationToken);
        var descending = string.Equals(query.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        members = (query.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "fullname" => descending
                ? members.OrderByDescending(x => x.FullName).ThenBy(x => x.MemberCode)
                : members.OrderBy(x => x.FullName).ThenBy(x => x.MemberCode),
            "joiningdate" => descending
                ? members.OrderByDescending(x => x.JoiningDate).ThenBy(x => x.MemberCode)
                : members.OrderBy(x => x.JoiningDate).ThenBy(x => x.MemberCode),
            "accountstatus" => descending
                ? members.OrderByDescending(x => x.AccountStatus).ThenBy(x => x.MemberCode)
                : members.OrderBy(x => x.AccountStatus).ThenBy(x => x.MemberCode),
            _ => descending
                ? members.OrderByDescending(x => x.MemberCode)
                : members.OrderBy(x => x.MemberCode)
        };

        var items = await members
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new MemberListItemResponse
            {
                Id = x.Id,
                MemberCode = x.MemberCode,
                FullName = x.FullName,
                MobileNumber = x.MobileNumber,
                Email = x.Email,
                JoiningDate = x.JoiningDate,
                AccountStatus = x.AccountStatus,
                HasPhoto = x.PhotoPath != null && x.PhotoPath != ""
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<MemberListItemResponse>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<MemberDetailsResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var member = await LoadMemberAsync(id, cancellationToken);
        return MapDetails(member);
    }

    public async Task<MemberCreatedResponse> CreateAsync(MemberUpsertRequest request, CancellationToken cancellationToken)
    {
        MemberValidator.Validate(request);
        var mobile = MobileNumber.Normalize(request.MobileNumber);
        await EnsureMobileAvailableAsync(mobile, null, cancellationToken);

        var now = DateTime.UtcNow;
        var pin = PinHasher.GeneratePin();
        var memberId = Guid.NewGuid();
        var memberCode = await AllocateMemberCodeAsync(request.JoiningDate.Year, cancellationToken);

        var user = new ApplicationUser
        {
            UserName = MemberAccountNames.ForMember(memberId),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            PhoneNumber = mobile,
            EmailConfirmed = false
        };

        var createUser = await _userManager.CreateAsync(user, Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "aA1!");
        if (!createUser.Succeeded)
        {
            throw new AppValidationException("The member account could not be created.");
        }

        await _userManager.AddToRoleAsync(user, IdentityRoles.Member);

        var member = new Member
        {
            Id = memberId,
            MemberCode = memberCode,
            UserId = user.Id,
            FullName = request.FullName.Trim(),
            MobileNumber = mobile,
            Email = NormalizeOptional(request.Email),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender ?? Gender.Unspecified,
            Address = NormalizeOptional(request.Address),
            EmergencyContactName = NormalizeOptional(request.EmergencyContactName),
            EmergencyContactPhone = string.IsNullOrWhiteSpace(request.EmergencyContactPhone)
                ? null
                : MobileNumber.Normalize(request.EmergencyContactPhone),
            JoiningDate = request.JoiningDate,
            AccountStatus = request.AccountStatus,
            PinHash = _pinHasher.Hash(pin),
            PinIssuedAtUtc = now,
            MustActivateDevice = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _dbContext.Members.Add(member);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await _userManager.DeleteAsync(user);
            throw new ConflictException("A member with the same mobile number or member code already exists.");
        }

        return new MemberCreatedResponse
        {
            Member = MapDetails(member),
            InitialPin = pin
        };
    }

    public async Task<MemberDetailsResponse> UpdateAsync(Guid id, MemberUpsertRequest request, CancellationToken cancellationToken)
    {
        MemberValidator.Validate(request);
        var member = await LoadMemberAsync(id, cancellationToken);
        var mobile = MobileNumber.Normalize(request.MobileNumber);
        await EnsureMobileAvailableAsync(mobile, id, cancellationToken);

        var mobileChanged = !string.Equals(member.MobileNumber, mobile, StringComparison.Ordinal);
        member.FullName = request.FullName.Trim();
        member.MobileNumber = mobile;
        member.Email = NormalizeOptional(request.Email);
        member.DateOfBirth = request.DateOfBirth;
        member.Gender = request.Gender ?? Gender.Unspecified;
        member.Address = NormalizeOptional(request.Address);
        member.EmergencyContactName = NormalizeOptional(request.EmergencyContactName);
        member.EmergencyContactPhone = string.IsNullOrWhiteSpace(request.EmergencyContactPhone)
            ? null
            : MobileNumber.Normalize(request.EmergencyContactPhone);
        member.JoiningDate = request.JoiningDate;
        member.AccountStatus = request.AccountStatus;
        member.UpdatedAtUtc = DateTime.UtcNow;
        if (mobileChanged)
        {
            member.MustActivateDevice = true;
            foreach (var device in member.Devices.Where(x => x.RevokedAtUtc is null))
            {
                device.RevokedAtUtc = DateTime.UtcNow;
            }

            await _dbContext.RevokeQrCredentialAsync(id, cancellationToken);
        }

        var user = await _userManager.FindByIdAsync(member.UserId);
        if (user is not null)
        {
            user.PhoneNumber = mobile;
            user.Email = member.Email;
            await _userManager.UpdateAsync(user);
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("A member with the same mobile number already exists.");
        }

        return MapDetails(member);
    }

    public async Task<MemberDetailsResponse> SetAccountStatusAsync(Guid id, MemberAccountStatus accountStatus, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(accountStatus) || accountStatus == 0)
        {
            throw new AppValidationException("Account status is invalid.");
        }

        var member = await LoadMemberAsync(id, cancellationToken);
        member.AccountStatus = accountStatus;
        member.UpdatedAtUtc = DateTime.UtcNow;

        var user = await _userManager.FindByIdAsync(member.UserId);
        if (user is not null)
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, accountStatus == MemberAccountStatus.Inactive ? DateTimeOffset.MaxValue : null);
        }

        if (accountStatus == MemberAccountStatus.Inactive)
        {
            foreach (var device in member.Devices.Where(x => x.RevokedAtUtc is null))
            {
                device.RevokedAtUtc = DateTime.UtcNow;
            }

            await _dbContext.RevokeQrCredentialAsync(id, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapDetails(member);
    }

    public async Task<PinResetResponse> ResetPinAsync(Guid id, CancellationToken cancellationToken)
    {
        var member = await LoadMemberAsync(id, cancellationToken);
        var pin = PinHasher.GeneratePin();
        member.PinHash = _pinHasher.Hash(pin);
        member.PinIssuedAtUtc = DateTime.UtcNow;
        member.PinFailedAttemptCount = 0;
        member.PinLockoutEndUtc = null;
        member.MustActivateDevice = true;
        member.UpdatedAtUtc = DateTime.UtcNow;

        foreach (var device in member.Devices.Where(x => x.RevokedAtUtc is null))
        {
            device.RevokedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.RevokeQrCredentialAsync(id, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new PinResetResponse { InitialPin = pin };
    }

    public async Task RevokeDeviceAsync(Guid memberId, Guid deviceId, CancellationToken cancellationToken)
    {
        var member = await LoadMemberAsync(memberId, cancellationToken);
        var device = member.Devices.FirstOrDefault(x => x.Id == deviceId)
            ?? throw new NotFoundException("The device was not found.");

        if (device.RevokedAtUtc is null)
        {
            device.RevokedAtUtc = DateTime.UtcNow;
            member.UpdatedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task SavePhotoAsync(Guid id, Stream content, string contentType, string fileName, CancellationToken cancellationToken)
    {
        var member = await LoadMemberAsync(id, cancellationToken);
        var storedName = await _photoStore.SaveAsync(id, content, contentType, cancellationToken);
        member.PhotoPath = storedName;
        member.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        _photoStore.DeleteReplaced(id, storedName);
    }

    public async Task<(Stream Content, string ContentType)?> GetPhotoAsync(Guid id, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The member was not found.");
        return _photoStore.Open(member.PhotoPath);
    }

    private async Task<Member> LoadMemberAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _dbContext.Members
            .Include(x => x.Devices)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The member was not found.");
    }

    private async Task EnsureMobileAvailableAsync(string mobile, Guid? currentMemberId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Members.AnyAsync(
            x => x.MobileNumber == mobile && (!currentMemberId.HasValue || x.Id != currentMemberId.Value),
            cancellationToken);
        if (exists)
        {
            throw new ConflictException("A member with this mobile number already exists.");
        }
    }

    private async Task<string> AllocateMemberCodeAsync(int year, CancellationToken cancellationToken)
    {
        var sequence = await _dbContext.MemberCodeSequences.FirstOrDefaultAsync(x => x.Year == year, cancellationToken);
        if (sequence is null)
        {
            sequence = new MemberCodeSequence { Year = year, LastValue = 0 };
            _dbContext.MemberCodeSequences.Add(sequence);
        }

        sequence.LastValue++;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MemberCode.Format(year, sequence.LastValue);
    }

    private static MemberDetailsResponse MapDetails(Member member)
    {
        return new MemberDetailsResponse
        {
            Id = member.Id,
            MemberCode = member.MemberCode,
            FullName = member.FullName,
            MobileNumber = member.MobileNumber,
            Email = member.Email,
            DateOfBirth = member.DateOfBirth,
            Gender = member.Gender,
            Address = member.Address,
            EmergencyContactName = member.EmergencyContactName,
            EmergencyContactPhone = member.EmergencyContactPhone,
            JoiningDate = member.JoiningDate,
            AccountStatus = member.AccountStatus,
            HasPhoto = !string.IsNullOrWhiteSpace(member.PhotoPath),
            HasAccount = !string.IsNullOrWhiteSpace(member.UserId),
            PinIssuedAtUtc = member.PinIssuedAtUtc,
            CreatedAtUtc = member.CreatedAtUtc,
            UpdatedAtUtc = member.UpdatedAtUtc,
            Devices = member.Devices
                .OrderByDescending(x => x.CreatedAtUtc)
                .Select(x => new MemberDeviceResponse
                {
                    Id = x.Id,
                    DeviceName = x.DeviceName,
                    CreatedAtUtc = x.CreatedAtUtc,
                    LastSeenAtUtc = x.LastSeenAtUtc,
                    RevokedAtUtc = x.RevokedAtUtc,
                    IsRevoked = x.RevokedAtUtc.HasValue
                })
                .ToArray()
        };
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
