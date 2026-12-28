using GymManagement.Application.Common;
using GymManagement.Domain.Members;

namespace GymManagement.Application.Attendance;

public static class AttendanceValidator
{
    public static void ValidateActivate(ActivateDeviceRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (!MobileNumber.IsValid(request.MobileNumber))
        {
            errors["mobileNumber"] = ["Enter a valid 10-digit mobile number."];
        }

        if (string.IsNullOrWhiteSpace(request.Pin) || request.Pin.Trim().Length != 6 || !request.Pin.Trim().All(char.IsDigit))
        {
            errors["pin"] = ["Activation PIN must be 6 digits."];
        }

        if (!string.IsNullOrWhiteSpace(request.DeviceName) && request.DeviceName.Trim().Length > 120)
        {
            errors["deviceName"] = ["Device name cannot exceed 120 characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The activation details are invalid.", errors);
        }
    }

    public static void ValidateList(AttendanceListQuery query)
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

        if (errors.Count > 0)
        {
            throw new AppValidationException("The attendance list query is invalid.", errors);
        }
    }

    public static void ValidateManual(ManualAttendanceRequest request)
    {
        if (request.MemberId == Guid.Empty)
        {
            throw new AppValidationException(
                "The attendance details are invalid.",
                new Dictionary<string, string[]> { ["memberId"] = ["A member is required."] });
        }
    }

    public static void ValidateCorrection(CorrectAttendanceRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.CheckInAtUtc == default)
        {
            errors["checkInAtUtc"] = ["A corrected check-in time is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 400)
        {
            errors["reason"] = ["Correction reason must be between 3 and 400 characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The attendance correction is invalid.", errors);
        }
    }

    public static void ValidateSettings(AttendanceSettingsUpdateRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.GymName) || request.GymName.Trim().Length > 150)
        {
            errors["gymName"] = ["Gym name is required and cannot exceed 150 characters."];
        }

        if (string.IsNullOrWhiteSpace(request.AttendanceUrl) ||
            !Uri.TryCreate(request.AttendanceUrl.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errors["attendanceUrl"] = ["Attendance URL must be an absolute http or https URL."];
        }

        if (request.MaxActiveDevices is < 1 or > 10)
        {
            errors["maxActiveDevices"] = ["Maximum active devices must be between 1 and 10."];
        }

        if (request.MonthlyAttendanceGoalDays is < 1 or > 31)
        {
            errors["monthlyAttendanceGoalDays"] = ["Monthly attendance goal must be between 1 and 31 days."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The attendance settings are invalid.", errors);
        }
    }
}
