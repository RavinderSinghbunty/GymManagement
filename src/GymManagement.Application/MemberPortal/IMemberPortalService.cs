using GymManagement.Application.Payments;

namespace GymManagement.Application.MemberPortal;

public interface IMemberPortalService
{
    Task<MemberPortalDashboardResponse> GetDashboardAsync(CancellationToken cancellationToken);
    Task<MemberPortalProfileResponse> GetProfileAsync(CancellationToken cancellationToken);
    Task<MemberPortalProfileResponse> UpdateProfileAsync(MemberPortalProfileUpdateRequest request, CancellationToken cancellationToken);
    Task<MemberPortalMembershipResponse> GetMembershipAsync(CancellationToken cancellationToken);
    Task<MemberPortalPaymentsResponse> GetPaymentsAsync(CancellationToken cancellationToken);
    Task<PaymentReceiptResponse> GetReceiptAsync(Guid paymentId, CancellationToken cancellationToken);
    Task<MemberPortalAttendanceResponse> GetAttendanceAsync(MemberPortalAttendanceQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<MemberPortalDeviceResponse>> GetDevicesAsync(CancellationToken cancellationToken);
    Task RevokeDeviceAsync(Guid deviceId, CancellationToken cancellationToken);
}
