using GymManagement.Application.Common;
using GymManagement.Application.Consistency;

namespace GymManagement.UnitTests;

public class WorkoutConsistencyValidatorTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Accepts_supported_weekly_targets(int target)
    {
        WorkoutConsistencyValidator.ValidateGoal(new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = target });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public void Rejects_unsupported_weekly_targets(int target)
    {
        var exception = Assert.Throws<AppValidationException>(() =>
            WorkoutConsistencyValidator.ValidateGoal(new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = target }));
        Assert.Contains("targetWorkouts", exception.Errors.Keys);
    }

    [Fact]
    public void Rejects_invalid_admin_paging()
    {
        Assert.Throws<AppValidationException>(() =>
            WorkoutConsistencyValidator.ValidateAdminQuery(new AdminWorkoutConsistencyQuery { Page = 0, PageSize = 10 }));
        Assert.Throws<AppValidationException>(() =>
            WorkoutConsistencyValidator.ValidateAdminQuery(new AdminWorkoutConsistencyQuery { Page = 1, PageSize = 100 }));
    }
}
