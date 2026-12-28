using GymManagement.Application.Common;
using GymManagement.Application.MembershipPlans;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class MembershipPlanValidatorTests
{
    [Fact]
    public void Accepts_valid_plan()
    {
        MembershipPlanValidator.Validate(ValidPlan());
    }

    [Fact]
    public void Rejects_invalid_duration_and_price()
    {
        var request = ValidPlan();
        request.DurationValue = 0;
        request.Price = 0;

        var exception = Assert.Throws<AppValidationException>(() => MembershipPlanValidator.Validate(request));
        Assert.True(exception.Errors.ContainsKey("durationValue"));
        Assert.True(exception.Errors.ContainsKey("price"));
    }

    private static MembershipPlanUpsertRequest ValidPlan() => new()
    {
        Name = "Monthly",
        DurationValue = 1,
        DurationUnit = DurationUnit.Months,
        Price = 1500.00m,
        Status = MembershipPlanStatus.Active
    };
}
