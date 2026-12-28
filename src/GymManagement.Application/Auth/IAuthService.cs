namespace GymManagement.Application.Auth;

public interface IAuthService
{
    Task<CurrentUserResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
    Task LogoutAsync();
    Task<CurrentUserResponse> GetCurrentUserAsync(CancellationToken cancellationToken);
}
