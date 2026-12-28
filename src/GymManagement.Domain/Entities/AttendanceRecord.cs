using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class AttendanceRecord
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid? MemberDeviceId { get; set; }
    public Guid? KioskId { get; set; }
    public DateTime CheckInAtUtc { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public AttendanceMethod Method { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public DateTime OriginalCheckInAtUtc { get; set; }
    public DateOnly OriginalAttendanceDate { get; set; }
    public AttendanceMethod OriginalMethod { get; set; }
    public DateTime? CorrectedAtUtc { get; set; }
    public string? CorrectedByUserId { get; set; }
    public string? CorrectedByUserName { get; set; }
    public string? CorrectionReason { get; set; }

    public Member Member { get; set; } = null!;
    public MemberDevice? MemberDevice { get; set; }
    public AttendanceKiosk? Kiosk { get; set; }
}
