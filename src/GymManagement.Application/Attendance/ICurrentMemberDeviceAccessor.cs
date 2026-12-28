namespace GymManagement.Application.Attendance;

public interface ICurrentMemberDeviceAccessor
{
    Guid MemberId { get; }
    Guid DeviceId { get; }
}
