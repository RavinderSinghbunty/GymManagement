using GymManagement.Application.Common;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Members;

namespace GymManagement.Application.MemberPortal;

public static class MemberPortalValidator
{
    public static void ValidateProfile(MemberPortalProfileUpdateRequest request)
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

        if (!string.IsNullOrWhiteSpace(request.EmergencyContactPhone) && !MobileNumber.IsValid(request.EmergencyContactPhone))
        {
            errors["emergencyContactPhone"] = ["Enter a valid emergency contact mobile number."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The profile details are invalid.", errors);
        }
    }

    public static void ValidateAttendance(MemberPortalAttendanceQuery query)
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

        if (query.From.HasValue && query.To.HasValue && query.From > query.To)
        {
            errors["from"] = ["From date cannot be after to date."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The attendance query is invalid.", errors);
        }
    }
}
