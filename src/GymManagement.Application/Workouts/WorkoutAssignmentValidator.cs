using GymManagement.Application.Common;
using GymManagement.Domain;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.Workouts;

public static class WorkoutAssignmentValidator
{
    public static void ValidateAssign(AssignWorkoutPlanRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.MemberId == Guid.Empty)
        {
            errors["memberId"] = ["Select a member."];
        }

        if (request.WorkoutPlanId == Guid.Empty)
        {
            errors["workoutPlanId"] = ["Select a workout plan."];
        }

        if (request.StartDate == default)
        {
            errors["startDate"] = ["Start date is required."];
        }

        if (request.PlannedEndDate.HasValue && request.PlannedEndDate.Value < request.StartDate)
        {
            errors["plannedEndDate"] = ["Planned end date cannot be before the start date."];
        }

        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > 400)
        {
            errors["notes"] = ["Notes cannot exceed 400 characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The workout assignment details are invalid.", errors);
        }
    }

    public static void ValidateQuery(WorkoutAssignmentListQuery query)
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

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
        {
            errors["status"] = ["Assignment status is invalid."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The assignment list query is invalid.", errors);
        }
    }

    public static void ValidateEnd(EndWorkoutAssignmentRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > 400)
        {
            throw new AppValidationException(
                "The assignment end request is invalid.",
                new Dictionary<string, string[]> { ["notes"] = ["Notes cannot exceed 400 characters."] });
        }
    }

    public static int TodayDayNumber()
    {
        var day = GymTimeZone.Today().DayOfWeek;
        return day == DayOfWeek.Sunday ? 7 : (int)day;
    }
}
