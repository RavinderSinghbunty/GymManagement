using GymManagement.Domain.Entities;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GymManagement.Infrastructure.Services;

public sealed class GymSettingsStore
{
    private readonly GymDbContext _dbContext;
    private readonly IConfiguration _configuration;

    public GymSettingsStore(GymDbContext dbContext, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _configuration = configuration;
    }

    public async Task<GymSettings> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await _dbContext.GymSettings.FirstOrDefaultAsync(x => x.Id == 1, cancellationToken);
        if (settings is not null)
        {
            return settings;
        }

        settings = new GymSettings
        {
            Id = 1,
            GymName = _configuration["Gym:Name"] ?? "Gym Management Portal",
            AttendanceUrl = _configuration["Attendance:Url"] ?? "http://localhost:5173/member/attendance",
            AllowExpiredMembership = bool.TryParse(_configuration["Attendance:AllowExpiredMembership"], out var allowExpired) && allowExpired,
            MaxActiveDevices = int.TryParse(_configuration["Attendance:MaxActiveDevices"], out var maxDevices) && maxDevices > 0
                ? maxDevices
                : 2,
            MonthlyAttendanceGoalDays = int.TryParse(_configuration["Attendance:MonthlyAttendanceGoalDays"], out var goalDays) && goalDays is >= 1 and <= 31
                ? goalDays
                : 12,
            UpdatedAtUtc = DateTime.UtcNow
        };
        _dbContext.GymSettings.Add(settings);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return settings;
    }
}
