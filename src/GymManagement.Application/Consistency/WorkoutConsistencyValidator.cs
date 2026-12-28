using GymManagement.Application.Common;
using GymManagement.Application.Engagement;
using GymManagement.Domain.Workouts;

namespace GymManagement.Application.Consistency;

public static class WorkoutConsistencyValidator
{
    public static void ValidateGoal(UpdateWeeklyWorkoutGoalRequest request)
    {
        if (!WorkoutConsistencyCalculator.IsValidTarget(request.TargetWorkouts))
        {
            throw new AppValidationException(
                "The weekly workout goal is invalid.",
                new Dictionary<string, string[]>
                {
                    ["targetWorkouts"] = ["Choose a weekly target between 2 and 6 workouts."]
                });
        }
    }

    public static void ValidateAdminQuery(AdminWorkoutConsistencyQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        if (query.Page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (query.PageSize is < 1 or > 50)
        {
            errors["pageSize"] = ["Page size must be between 1 and 50."];
        }

        if (!string.IsNullOrWhiteSpace(query.Search) && query.Search.Trim().Length > 150)
        {
            errors["search"] = ["Search cannot exceed 150 characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The workout consistency query is invalid.", errors);
        }

        EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
    }
}
