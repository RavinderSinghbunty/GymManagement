using GymManagement.Application.Common;
using GymManagement.Application.MemberPortal;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class MemberPortalValidatorTests
{
    [Fact]
    public void Accepts_valid_profile_update()
    {
        MemberPortalValidator.ValidateProfile(ValidProfile());
    }

    [Fact]
    public void Rejects_invalid_profile_fields()
    {
        var request = ValidProfile();
        request.FullName = "A";
        request.MobileNumber = "123";
        request.Email = "not-an-email";
        request.DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        request.Gender = (Gender)99;
        request.EmergencyContactPhone = "12";

        var exception = Assert.Throws<AppValidationException>(() => MemberPortalValidator.ValidateProfile(request));
        Assert.True(exception.Errors.ContainsKey("fullName"));
        Assert.True(exception.Errors.ContainsKey("mobileNumber"));
        Assert.True(exception.Errors.ContainsKey("email"));
        Assert.True(exception.Errors.ContainsKey("dateOfBirth"));
        Assert.True(exception.Errors.ContainsKey("gender"));
        Assert.True(exception.Errors.ContainsKey("emergencyContactPhone"));
    }

    [Fact]
    public void Rejects_invalid_attendance_query()
    {
        var exception = Assert.Throws<AppValidationException>(() =>
            MemberPortalValidator.ValidateAttendance(new MemberPortalAttendanceQuery
            {
                Page = 0,
                PageSize = 200,
                From = new DateOnly(2026, 4, 10),
                To = new DateOnly(2026, 4, 1)
            }));

        Assert.True(exception.Errors.ContainsKey("page"));
        Assert.True(exception.Errors.ContainsKey("pageSize"));
        Assert.True(exception.Errors.ContainsKey("from"));
    }

    private static MemberPortalProfileUpdateRequest ValidProfile() => new()
    {
        FullName = "Portal Member",
        MobileNumber = "9876543210",
        Email = "member@local.test",
        Gender = Gender.Female
    };
}
