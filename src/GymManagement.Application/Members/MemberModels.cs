using GymManagement.Domain.Enums;

namespace GymManagement.Application.Members;

public sealed class MemberListQuery
{
    public string? Search { get; set; }
    public MemberAccountStatus? AccountStatus { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class MemberUpsertRequest
{
    public string FullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender? Gender { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly JoiningDate { get; set; }
    public MemberAccountStatus AccountStatus { get; set; } = MemberAccountStatus.Active;
}

public sealed class MemberListItemResponse
{
    public Guid Id { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly JoiningDate { get; set; }
    public MemberAccountStatus AccountStatus { get; set; }
    public bool HasPhoto { get; set; }
}

public sealed class MemberDetailsResponse
{
    public Guid Id { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly JoiningDate { get; set; }
    public MemberAccountStatus AccountStatus { get; set; }
    public bool HasPhoto { get; set; }
    public bool HasAccount { get; set; }
    public DateTime PinIssuedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public IReadOnlyList<MemberDeviceResponse> Devices { get; set; } = [];
}

public sealed class MemberCreatedResponse
{
    public required MemberDetailsResponse Member { get; init; }
    public required string InitialPin { get; init; }
}

public sealed class PinResetResponse
{
    public required string InitialPin { get; init; }
}

public sealed class MemberDeviceResponse
{
    public Guid Id { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public bool IsRevoked { get; set; }
}
