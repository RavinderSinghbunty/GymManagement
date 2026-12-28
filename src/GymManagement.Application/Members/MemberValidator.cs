using GymManagement.Application.Common;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Members;

namespace GymManagement.Application.Members;

public static class MemberValidator
{
    public static void Validate(MemberUpsertRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length is < 2 or > 150)
        {
            errors["fullName"] = ["Full name must be between 2 and 150 characters."];
        }

        if (!MobileNumber.IsValid(request.MobileNumber))
        {
            errors["mobileNumber"] = ["Enter a valid 10-digit mobile number."];
        }

        if (!string.IsNullOrWhiteSpace(request.Email) && !request.Email.Contains('@', StringComparison.Ordinal))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        if (request.DateOfBirth.HasValue && request.DateOfBirth.Value > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            errors["dateOfBirth"] = ["Date of birth cannot be in the future."];
        }

        if (request.Gender.HasValue && !Enum.IsDefined(request.Gender.Value))
        {
            errors["gender"] = ["Gender is invalid."];
        }

        if (request.JoiningDate == default)
        {
            errors["joiningDate"] = ["Joining date is required."];
        }

        if (!Enum.IsDefined(request.AccountStatus) || request.AccountStatus == 0)
        {
            errors["accountStatus"] = ["Account status is invalid."];
        }

        if (!string.IsNullOrWhiteSpace(request.EmergencyContactPhone) && !MobileNumber.IsValid(request.EmergencyContactPhone))
        {
            errors["emergencyContactPhone"] = ["Enter a valid emergency contact mobile number."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The member details are invalid.", errors);
        }
    }

    public static void ValidateQuery(MemberListQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        if (query.Page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (query.PageSize is < 1 or > 100)
        {
            errors["pageSize"] = ["Page size must be between 1 and 100."];
        }

        if (query.AccountStatus.HasValue && !Enum.IsDefined(query.AccountStatus.Value))
        {
            errors["accountStatus"] = ["Account status is invalid."];
        }

        if (!string.IsNullOrWhiteSpace(query.SortBy) &&
            !IsAllowedSortField(query.SortBy))
        {
            errors["sortBy"] = ["Sort field is invalid."];
        }

        if (!string.IsNullOrWhiteSpace(query.SortDirection) &&
            !string.Equals(query.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(query.SortDirection, "desc", StringComparison.OrdinalIgnoreCase))
        {
            errors["sortDirection"] = ["Sort direction must be asc or desc."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The member list query is invalid.", errors);
        }
    }

    private static bool IsAllowedSortField(string sortBy) =>
        string.Equals(sortBy, "memberCode", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sortBy, "fullName", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sortBy, "joiningDate", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(sortBy, "accountStatus", StringComparison.OrdinalIgnoreCase);
}
