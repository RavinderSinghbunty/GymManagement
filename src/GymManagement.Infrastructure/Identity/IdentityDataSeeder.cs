using GymManagement.Domain.Members;
using GymManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymManagement.Infrastructure.Identity;

public sealed class IdentityDataSeeder : IHostedService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly IServiceProvider _serviceProvider;
    private readonly IHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<IdentityDataSeeder> _logger;

    public IdentityDataSeeder(
        IServiceProvider serviceProvider,
        IHostEnvironment environment,
        IConfiguration configuration,
        ILogger<IdentityDataSeeder> logger)
    {
        _serviceProvider = serviceProvider;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_environment.IsDevelopment() && !_environment.IsEnvironment("Testing"))
        {
            return;
        }

        await Gate.WaitAsync(cancellationToken);
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var dbContext = scope.ServiceProvider.GetRequiredService<GymDbContext>();

            await EnsureRoleAsync(roleManager, IdentityRoles.Admin);
            await EnsureRoleAsync(roleManager, IdentityRoles.Member);
            await AlignMemberUserNamesAsync(dbContext, userManager, cancellationToken);

            var userName = _configuration["Admin:UserName"];
            var password = _configuration["Admin:Password"];
            var email = _configuration["Admin:Email"];

            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("Admin account was not provisioned because Admin credentials are not configured.");
                return;
            }

            await EnsureUserAsync(userManager, userName.Trim(), password, email, IdentityRoles.Admin);

            if (_environment.IsEnvironment("Testing"))
            {
                await EnsureUserAsync(userManager, "test-member", "TestMember#2026", null, IdentityRoles.Member);
            }

            _logger.LogInformation("Identity roles and development accounts are ready.");
        }
        finally
        {
            Gate.Release();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static async Task AlignMemberUserNamesAsync(
        GymDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        CancellationToken cancellationToken)
    {
        var members = await dbContext.Members
            .AsNoTracking()
            .Select(x => new { x.Id, x.UserId, x.MemberCode })
            .ToListAsync(cancellationToken);

        foreach (var member in members)
        {
            var user = await userManager.FindByIdAsync(member.UserId);
            if (user is null)
            {
                continue;
            }

            var expectedUserName = MemberAccountNames.ForMember(member.Id);
            if (string.Equals(user.UserName, expectedUserName, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.Equals(user.UserName, member.MemberCode, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var renamed = await userManager.SetUserNameAsync(user, expectedUserName);
            if (!renamed.Succeeded)
            {
                throw new InvalidOperationException("A member account name could not be aligned.");
            }
        }
    }

    private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
    {
        if (await roleManager.RoleExistsAsync(roleName))
        {
            return;
        }

        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded && !await roleManager.RoleExistsAsync(roleName))
        {
            throw new InvalidOperationException($"The {roleName} role could not be created.");
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName,
        string password,
        string? email,
        string roleName)
    {
        var existing = await userManager.FindByNameAsync(userName);
        if (existing is null)
        {
            existing = new ApplicationUser
            {
                UserName = userName,
                Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
                EmailConfirmed = true
            };

            var created = await userManager.CreateAsync(existing, password);
            if (!created.Succeeded)
            {
                existing = await userManager.FindByNameAsync(userName);
                if (existing is null)
                {
                    throw new InvalidOperationException("A required development account could not be provisioned.");
                }
            }
        }

        if (!await userManager.IsInRoleAsync(existing, roleName))
        {
            await userManager.AddToRoleAsync(existing, roleName);
        }
    }
}
