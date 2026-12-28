namespace GymManagement.Application.Auth;

public sealed class LoginRequest
{
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class CurrentUserResponse
{
    public string UserName { get; set; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = [];
}
