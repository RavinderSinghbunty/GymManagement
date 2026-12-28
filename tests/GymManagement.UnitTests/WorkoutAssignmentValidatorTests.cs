using GymManagement.Application.Common;
using GymManagement.Application.Workouts;

namespace GymManagement.UnitTests;

public class WorkoutAssignmentValidatorTests
{
    [Fact]
    public void Accepts_valid_assignment()
    {
        WorkoutAssignmentValidator.ValidateAssign(new AssignWorkoutPlanRequest
        {
            MemberId = Guid.NewGuid(),
            WorkoutPlanId = Guid.NewGuid(),
            StartDate = new DateOnly(2026, 12, 26)
        });
    }

    [Fact]
    public void Rejects_end_date_before_start_date()
    {
        var exception = Assert.Throws<AppValidationException>(() =>
            WorkoutAssignmentValidator.ValidateAssign(new AssignWorkoutPlanRequest
            {
                MemberId = Guid.NewGuid(),
                WorkoutPlanId = Guid.NewGuid(),
                StartDate = new DateOnly(2026, 12, 26),
                PlannedEndDate = new DateOnly(2026, 12, 25)
            }));
        Assert.True(exception.Errors.ContainsKey("plannedEndDate"));
    }
}
