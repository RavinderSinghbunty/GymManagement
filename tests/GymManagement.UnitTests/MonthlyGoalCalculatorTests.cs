using GymManagement.Domain.Engagement;

namespace GymManagement.UnitTests;

public class MonthlyGoalCalculatorTests
{
    [Fact]
    public void Default_target_is_twelve_days()
    {
        Assert.Equal(12, MonthlyGoalCalculator.DefaultTargetDays);
        Assert.True(MonthlyGoalCalculator.IsValidTarget(12));
    }

    [Fact]
    public void Incomplete_goal_reports_remaining_days()
    {
        Assert.False(MonthlyGoalCalculator.IsComplete(3, 12));
        Assert.Equal(9, MonthlyGoalCalculator.RemainingDays(3, 12));
        Assert.Equal(25, MonthlyGoalCalculator.ProgressPercent(3, 12));
    }

    [Fact]
    public void Completed_goal_has_no_remaining_days()
    {
        Assert.True(MonthlyGoalCalculator.IsComplete(12, 12));
        Assert.Equal(0, MonthlyGoalCalculator.RemainingDays(12, 12));
        Assert.Equal(100, MonthlyGoalCalculator.ProgressPercent(14, 12));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void Rejects_invalid_targets(int target)
    {
        Assert.False(MonthlyGoalCalculator.IsValidTarget(target));
    }
}
