namespace GymManagement.Domain.Entities;

public class MonthlyAttendanceGoal
{
    public Guid Id { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int TargetDays { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
