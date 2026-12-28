namespace GymManagement.Application.Payments;

public interface ICurrentAdminAccessor
{
    string UserId { get; }
    string UserName { get; }
}
