using GymManagement.Application.Auth;
using GymManagement.Application.Common;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace GymManagement.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AuthService(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    public async Task<CurrentUserResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new AppValidationException("Username and password are required.");
        }

        var user = await _userManager.FindByNameAsync(request.UserName.Trim());
        if (user is null)
        {
            throw new UnauthorizedAppException("Invalid username or password.");
        }

        var result = await _signInManager.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            throw new UnauthorizedAppException("Invalid username or password.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        return new CurrentUserResponse
        {
            UserName = user.UserName ?? request.UserName,
            Roles = roles.ToArray()
        };
    }

    public Task LogoutAsync() => _signInManager.SignOutAsync();

    public async Task<CurrentUserResponse> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(_signInManager.Context.User);
        if (user is null)
        {
            throw new UnauthorizedAppException("Authentication is required.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        return new CurrentUserResponse
        {
            UserName = user.UserName ?? string.Empty,
            Roles = roles.ToArray()
        };
    }
}
