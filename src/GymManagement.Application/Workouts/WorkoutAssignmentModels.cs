using GymManagement.Domain.Enums;

namespace GymManagement.Application.Workouts;

public sealed class WorkoutAssignmentListQuery
{
    public Guid? MemberId { get; set; }
    public WorkoutAssignmentStatus? Status { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class AssignWorkoutPlanRequest
{
    public Guid MemberId { get; set; }
    public Guid WorkoutPlanId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? PlannedEndDate { get; set; }
    public string? Notes { get; set; }
    public bool ReplaceExisting { get; set; }
}

public sealed class EndWorkoutAssignmentRequest
{
    public string? Notes { get; set; }
}

public sealed class WorkoutAssignmentResponse
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public Guid WorkoutPlanId { get; set; }
    public Guid WorkoutPlanVersionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? PlannedEndDate { get; set; }
    public WorkoutAssignmentStatus Status { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
}

public sealed class MemberWorkoutAssignmentHistoryResponse
{
    public WorkoutAssignmentResponse? Current { get; set; }
    public IReadOnlyList<WorkoutAssignmentResponse> History { get; set; } = [];
}

public sealed class MemberAssignedWorkoutResponse
{
    public WorkoutAssignmentResponse? Assignment { get; set; }
    public WorkoutPlanVersionResponse? Plan { get; set; }
    public WorkoutDayResponse? Today { get; set; }
    public string SafetyReminder { get; set; } = "Use appropriate technique. Stop if you feel pain and seek qualified guidance where necessary.";
}
