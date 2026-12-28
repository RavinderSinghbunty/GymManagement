namespace GymManagement.Domain.Entities;

public class GymSettings
{
    public int Id { get; set; }
    public string GymName { get; set; } = "Gym Management Portal";
    public string AttendanceUrl { get; set; } = string.Empty;
    public bool AllowExpiredMembership { get; set; }
    public int MaxActiveDevices { get; set; } = 2;
    public int MonthlyAttendanceGoalDays { get; set; } = 12;
    public DateTime UpdatedAtUtc { get; set; }
}
