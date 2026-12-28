using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class Member
{
    public Guid Id { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender Gender { get; set; } = Gender.Unspecified;
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly JoiningDate { get; set; }
    public string? PhotoPath { get; set; }
    public MemberAccountStatus AccountStatus { get; set; } = MemberAccountStatus.Active;
    public string PinHash { get; set; } = string.Empty;
    public DateTime PinIssuedAtUtc { get; set; }
    public int PinFailedAttemptCount { get; set; }
    public DateTime? PinLockoutEndUtc { get; set; }
    public bool MustActivateDevice { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<MemberDevice> Devices { get; set; } = new List<MemberDevice>();
    public ICollection<MemberSubscription> Subscriptions { get; set; } = new List<MemberSubscription>();
    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
    public ICollection<MemberAchievement> Achievements { get; set; } = new List<MemberAchievement>();
    public ICollection<MemberWorkoutAssignment> WorkoutAssignments { get; set; } = new List<MemberWorkoutAssignment>();
    public ICollection<WorkoutSession> WorkoutSessions { get; set; } = new List<WorkoutSession>();
    public ICollection<MemberWeeklyWorkoutGoal> WeeklyWorkoutGoals { get; set; } = new List<MemberWeeklyWorkoutGoal>();
    public ICollection<MemberWorkoutAchievement> WorkoutAchievements { get; set; } = new List<MemberWorkoutAchievement>();
}
