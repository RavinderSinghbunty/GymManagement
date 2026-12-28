using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class AttendanceKioskEvent
{
    public Guid Id { get; set; }
    public Guid KioskId { get; set; }
    public KioskEventType Type { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? ActorUserId { get; set; }
    public string? ActorUserName { get; set; }

    public AttendanceKiosk Kiosk { get; set; } = null!;
}
