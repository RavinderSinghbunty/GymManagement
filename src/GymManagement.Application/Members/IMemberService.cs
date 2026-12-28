using GymManagement.Application.Common;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.Members;

public interface IMemberService
{
    Task<PagedResult<MemberListItemResponse>> ListAsync(MemberListQuery query, CancellationToken cancellationToken);
    Task<MemberDetailsResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<MemberCreatedResponse> CreateAsync(MemberUpsertRequest request, CancellationToken cancellationToken);
    Task<MemberDetailsResponse> UpdateAsync(Guid id, MemberUpsertRequest request, CancellationToken cancellationToken);
    Task<MemberDetailsResponse> SetAccountStatusAsync(Guid id, MemberAccountStatus accountStatus, CancellationToken cancellationToken);
    Task<PinResetResponse> ResetPinAsync(Guid id, CancellationToken cancellationToken);
    Task RevokeDeviceAsync(Guid memberId, Guid deviceId, CancellationToken cancellationToken);
    Task SavePhotoAsync(Guid id, Stream content, string contentType, string fileName, CancellationToken cancellationToken);
    Task<(Stream Content, string ContentType)?> GetPhotoAsync(Guid id, CancellationToken cancellationToken);
}
