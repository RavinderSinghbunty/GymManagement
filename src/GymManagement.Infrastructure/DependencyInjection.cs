using GymManagement.Application;
using GymManagement.Application.Attendance;
using GymManagement.Application.Consistency;
using GymManagement.Application.MemberPortal;
using GymManagement.Application.Auth;
using GymManagement.Application.Dashboard;
using GymManagement.Application.Engagement;
using GymManagement.Application.Exercises;
using GymManagement.Application.Workouts;
using GymManagement.Application.Members;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Payments;
using GymManagement.Application.Performance;
using GymManagement.Application.Subscriptions;
using GymManagement.Infrastructure.Identity;
using GymManagement.Infrastructure.Persistence;
using GymManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GymManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        DatabaseConnectionGuard.EnsureForEnvironment(
            environment.EnvironmentName,
            connectionString,
            configuration[DatabaseConnectionGuard.ProductionDatabaseNameKey]);

        services.AddDbContext<GymDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(GymDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(3);
            }));

        services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = false;
                options.Password.RequiredLength = 8;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<GymDbContext>()
            .AddDefaultTokenProviders();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "GymManagement.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        services.AddScoped<PinHasher>();
        services.AddScoped<MemberPhotoStore>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<IMembershipPlanService, MembershipPlanService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddHttpContextAccessor();
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "GymManagement.Csrf";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        });
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, MemberDeviceAuthenticationHandler>(
                MemberDeviceAuthenticationDefaults.Scheme,
                _ => { })
            .AddScheme<AuthenticationSchemeOptions, KioskAuthenticationHandler>(
                KioskAuthenticationDefaults.Scheme,
                _ => { });
        services.AddAuthorization(options =>
        {
            options.AddPolicy("MemberDevice", policy =>
            {
                policy.AddAuthenticationSchemes(MemberDeviceAuthenticationDefaults.Scheme);
                policy.RequireAuthenticatedUser();
                policy.RequireRole("MemberDevice");
            });
            options.AddPolicy(KioskAuthenticationDefaults.Scheme, policy =>
            {
                policy.AddAuthenticationSchemes(KioskAuthenticationDefaults.Scheme);
                policy.RequireAuthenticatedUser();
                policy.RequireRole(KioskAuthenticationDefaults.Scheme);
            });
        });
        services.AddScoped<ICurrentAdminAccessor, CurrentAdminAccessor>();
        services.AddScoped<ICurrentMemberDeviceAccessor, CurrentMemberDeviceAccessor>();
        services.AddScoped<GymSettingsStore>();
        services.AddScoped<IMemberDeviceService, MemberDeviceService>();
        services.AddScoped<IMemberPortalService, MemberPortalService>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<ICurrentKioskAccessor, CurrentKioskAccessor>();
        services.AddScoped<IKioskService, KioskService>();
        services.AddScoped<IMemberQrService, MemberQrService>();
        services.AddScoped<IEngagementService, EngagementService>();
        services.AddScoped<IExerciseService, ExerciseService>();
        services.AddScoped<IWorkoutPlanService, WorkoutPlanService>();
        services.AddScoped<IWorkoutAssignmentService, WorkoutAssignmentService>();
        services.AddScoped<IWorkoutSessionService, WorkoutSessionService>();
        services.AddScoped<IWorkoutConsistencyService, WorkoutConsistencyService>();
        services.AddScoped<IWorkoutPerformanceService, WorkoutPerformanceService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddHostedService<IdentityDataSeeder>();

        services.AddHealthChecks()
            .AddDbContextCheck<GymDbContext>("database");

        return services;
    }
}
