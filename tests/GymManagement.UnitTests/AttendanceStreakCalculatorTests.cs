using GymManagement.Domain;
using GymManagement.Domain.Engagement;

namespace GymManagement.UnitTests;

public class AttendanceStreakCalculatorTests
{
    [Fact]
    public void First_attendance_today_starts_a_streak_of_one()
    {
        var today = new DateOnly(2026, 4, 10);
        Assert.Equal(1, AttendanceStreakCalculator.CurrentStreak([today], today));
        Assert.Equal(1, AttendanceStreakCalculator.LongestStreak([today]));
    }

    [Fact]
    public void Consecutive_days_increase_the_current_streak()
    {
        var today = new DateOnly(2026, 4, 10);
        var dates = new[] { today.AddDays(-2), today.AddDays(-1), today };
        Assert.Equal(3, AttendanceStreakCalculator.CurrentStreak(dates, today));
        Assert.Equal(3, AttendanceStreakCalculator.LongestStreak(dates));
    }

    [Fact]
    public void Broken_streak_resets_when_last_visit_is_before_yesterday()
    {
        var today = new DateOnly(2026, 4, 10);
        var dates = new[] { today.AddDays(-4), today.AddDays(-3) };
        Assert.Equal(0, AttendanceStreakCalculator.CurrentStreak(dates, today));
        Assert.Equal(2, AttendanceStreakCalculator.LongestStreak(dates));
    }

    [Fact]
    public void Attendance_yesterday_keeps_the_current_streak_active()
    {
        var today = new DateOnly(2026, 4, 10);
        var dates = new[] { today.AddDays(-2), today.AddDays(-1) };
        Assert.Equal(2, AttendanceStreakCalculator.CurrentStreak(dates, today));
    }

    [Fact]
    public void Duplicate_dates_count_as_one_attendance_day()
    {
        var today = new DateOnly(2026, 4, 10);
        var dates = new[] { today, today, today.AddDays(-1) };
        Assert.Equal(2, AttendanceStreakCalculator.CurrentStreak(dates, today));
        Assert.Equal(2, AttendanceStreakCalculator.LongestStreak(dates));
    }

    [Fact]
    public void Streaks_cross_month_and_year_boundaries()
    {
        var dates = new[]
        {
            new DateOnly(2025, 12, 30),
            new DateOnly(2025, 12, 31),
            new DateOnly(2026, 1, 1)
        };
        Assert.Equal(3, AttendanceStreakCalculator.CurrentStreak(dates, new DateOnly(2026, 1, 1)));
        Assert.Equal(3, AttendanceStreakCalculator.LongestStreak(dates));
    }

    [Fact]
    public void Kolkata_local_dates_are_used_instead_of_utc_calendar_dates()
    {
        var utcEvening = new DateTime(2026, 3, 31, 20, 0, 0, DateTimeKind.Utc);
        var localDate = GymTimeZone.ToLocalDate(utcEvening);
        Assert.Equal(new DateOnly(2026, 4, 1), localDate);
        Assert.Equal(1, AttendanceStreakCalculator.CurrentStreak([localDate], new DateOnly(2026, 4, 1)));
    }

    [Fact]
    public void First_date_reaching_streak_returns_the_milestone_day()
    {
        var dates = new[]
        {
            new DateOnly(2026, 4, 1),
            new DateOnly(2026, 4, 2),
            new DateOnly(2026, 4, 3)
        };
        Assert.Equal(new DateOnly(2026, 4, 3), AttendanceStreakCalculator.FirstDateReachingStreak(dates, 3));
    }
}
