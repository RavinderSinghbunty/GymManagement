using GymManagement.Application.Common;
using GymManagement.Application.Members;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class MemberValidatorTests
{
    [Fact]
    public void Accepts_valid_member()
    {
        MemberValidator.Validate(ValidRequest());
    }

    [Fact]
    public void Rejects_invalid_mobile_and_name()
    {
        var request = ValidRequest();
        request.FullName = "A";
        request.MobileNumber = "123";

        var exception = Assert.Throws<AppValidationException>(() => MemberValidator.Validate(request));
        Assert.True(exception.Errors.ContainsKey("fullName"));
        Assert.True(exception.Errors.ContainsKey("mobileNumber"));
    }

    [Fact]
    public void Rejects_invalid_sort_query()
    {
        var exception = Assert.Throws<AppValidationException>(() =>
            MemberValidator.ValidateQuery(new MemberListQuery
            {
                Page = 1,
                PageSize = 10,
                SortBy = "password",
                SortDirection = "sideways"
            }));

        Assert.True(exception.Errors.ContainsKey("sortBy"));
        Assert.True(exception.Errors.ContainsKey("sortDirection"));
    }

    private static MemberUpsertRequest ValidRequest() => new()
    {
        FullName = "Asha Verma",
        MobileNumber = "9876543210",
        JoiningDate = new DateOnly(2026, 1, 15),
        AccountStatus = MemberAccountStatus.Active
    };
}
