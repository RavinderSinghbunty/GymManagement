namespace GymManagement.Application.Attendance;

public interface IKioskService
{
    Task<IReadOnlyList<KioskResponse>> ListAsync(CancellationToken cancellationToken);
    Task<KioskActivationCodeResponse> RegisterAsync(RegisterKioskRequest request, CancellationToken cancellationToken);
    Task<KioskActivationCodeResponse> IssueActivationCodeAsync(Guid id, CancellationToken cancellationToken);
    Task RevokeAsync(Guid id, CancellationToken cancellationToken);
    Task<KioskActivationResult> ActivateAsync(ActivateKioskRequest request, CancellationToken cancellationToken);
    Task<KioskSessionResponse> GetSessionAsync(CancellationToken cancellationToken);
}

public interface IMemberQrService
{
    /// <param name="phoneCode">The code kept on the member's phone, if any.</param>
    Task<MemberQrResponse> GetAsync(string? phoneCode, CancellationToken cancellationToken);

    /// <summary>Creates a QR code only when the member has none.</summary>
    Task<MemberQrResponse> GenerateAsync(string? phoneCode, CancellationToken cancellationToken);

    /// <summary>Replaces the current QR code, which stops working immediately.</summary>
    Task<MemberQrResponse> RegenerateAsync(CancellationToken cancellationToken);
}

public interface ICurrentKioskAccessor
{
    Guid KioskId { get; }
}
