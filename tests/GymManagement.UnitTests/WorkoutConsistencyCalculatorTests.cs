using GymManagement.Domain;
using GymManagement.Domain.Workouts;

namespace GymManagement.UnitTests;

public class WorkoutConsistencyCalculatorTests
{
    [Fact]
    public void Default_target_uses_plan_frequency_or_three()
    {
        Assert.Equal(3, WorkoutConsistencyCalculator.ResolveDefaultTarget(null));
        Assert.Equal(4, WorkoutConsistencyCalculator.ResolveDefaultTarget(4));
        Assert.Equal(2, WorkoutConsistencyCalculator.ResolveDefaultTarget(1));
        Assert.Equal(6, WorkoutConsistencyCalculator.ResolveDefaultTarget(7));
        Assert.True(WorkoutConsistencyCalculator.IsValidTarget(2));
        Assert.True(WorkoutConsistencyCalculator.IsValidTarget(6));
        Assert.False(WorkoutConsistencyCalculator.IsValidTarget(1));
        Assert.False(WorkoutConsistencyCalculator.IsValidTarget(7));
    }

    [Fact]
    public void Consecutive_training_days_increase_the_streak()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = TrainingDays(today.AddDays(-2), today);
        var completed = Dates(today.AddDays(-2), today.AddDays(-1), today);
        Assert.Equal(3, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
        Assert.Equal(3, WorkoutConsistencyCalculator.LongestStreak(completed, schedule.Values.ToArray(), today));
    }

    [Fact]
    public void Rest_days_between_training_days_do_not_break_the_streak()
    {
        var monday = new DateOnly(2026, 4, 6);
        var wednesday = monday.AddDays(2);
        var schedule = new Dictionary<DateOnly, WorkoutScheduleDay>
        {
            [monday] = new(monday, true, true),
            [monday.AddDays(1)] = new(monday.AddDays(1), true, false),
            [wednesday] = new(wednesday, true, true)
        };
        var completed = Dates(monday, wednesday);
        Assert.Equal(2, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, wednesday));
        Assert.Equal(2, WorkoutConsistencyCalculator.LongestStreak(completed, schedule.Values.ToArray(), wednesday));
    }

    [Fact]
    public void Missed_training_day_breaks_the_current_streak()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = TrainingDays(today.AddDays(-3), today);
        var completed = Dates(today.AddDays(-3), today);
        Assert.Equal(1, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
        Assert.Equal(1, WorkoutConsistencyCalculator.LongestStreak(completed, schedule.Values.ToArray(), today));
    }

    [Fact]
    public void Completed_workout_today_extends_the_streak()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = TrainingDays(today.AddDays(-1), today);
        var completed = Dates(today.AddDays(-1), today);
        Assert.Equal(2, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
    }

    [Fact]
    public void Incomplete_workout_today_does_not_break_the_streak()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = TrainingDays(today.AddDays(-2), today);
        var completed = Dates(today.AddDays(-2), today.AddDays(-1));
        Assert.Equal(2, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
    }

    [Fact]
    public void Completed_workout_yesterday_keeps_the_streak_active()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = TrainingDays(today.AddDays(-2), today.AddDays(-1));
        schedule[today] = new WorkoutScheduleDay(today, true, false);
        var completed = Dates(today.AddDays(-2), today.AddDays(-1));
        Assert.Equal(2, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
    }

    [Fact]
    public void Unassigned_days_do_not_count_as_missed_training_days()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = new Dictionary<DateOnly, WorkoutScheduleDay>
        {
            [today.AddDays(-2)] = new(today.AddDays(-2), true, true),
            [today.AddDays(-1)] = new(today.AddDays(-1), false, false),
            [today] = new(today, true, true)
        };
        var completed = Dates(today.AddDays(-2), today);
        Assert.Equal(2, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
    }

    [Fact]
    public void Plan_schedule_changes_use_the_schedule_for_each_date()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = new Dictionary<DateOnly, WorkoutScheduleDay>
        {
            [today.AddDays(-2)] = new(today.AddDays(-2), true, true),
            [today.AddDays(-1)] = new(today.AddDays(-1), true, false),
            [today] = new(today, true, true)
        };
        var completed = Dates(today.AddDays(-2), today);
        Assert.Equal(2, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
    }

    [Fact]
    public void Streaks_cross_month_and_year_boundaries()
    {
        var today = new DateOnly(2026, 1, 1);
        var schedule = TrainingDays(new DateOnly(2025, 12, 30), today);
        var completed = Dates(new DateOnly(2025, 12, 30), new DateOnly(2025, 12, 31), today);
        Assert.Equal(3, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
        Assert.Equal(3, WorkoutConsistencyCalculator.LongestStreak(completed, schedule.Values.ToArray(), today));
    }

    [Fact]
    public void Kolkata_local_dates_are_used_instead_of_utc_calendar_dates()
    {
        var utcEvening = new DateTime(2026, 3, 31, 20, 0, 0, DateTimeKind.Utc);
        var localDate = GymTimeZone.ToLocalDate(utcEvening);
        Assert.Equal(new DateOnly(2026, 4, 1), localDate);
        var schedule = TrainingDays(localDate, localDate);
        Assert.Equal(1, WorkoutConsistencyCalculator.CurrentStreak(Dates(localDate), schedule, localDate));
    }

    [Fact]
    public void No_assigned_plan_produces_no_streak()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = new Dictionary<DateOnly, WorkoutScheduleDay>
        {
            [today] = new(today, false, false)
        };
        Assert.Equal(0, WorkoutConsistencyCalculator.CurrentStreak(Dates(today), schedule, today));
        Assert.Equal(0, WorkoutConsistencyCalculator.LongestStreak(Dates(today), schedule.Values.ToArray(), today));
    }

    [Fact]
    public void Duplicate_completed_dates_count_once()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = TrainingDays(today, today);
        var completed = new HashSet<DateOnly> { today, today };
        Assert.Equal(1, WorkoutConsistencyCalculator.CurrentStreak(completed, schedule, today));
    }

    [Fact]
    public void Consistency_excludes_rest_unassigned_and_future_days()
    {
        var today = new DateOnly(2026, 4, 10);
        var schedule = new[]
        {
            new WorkoutScheduleDay(today.AddDays(-3), true, true),
            new WorkoutScheduleDay(today.AddDays(-2), true, false),
            new WorkoutScheduleDay(today.AddDays(-1), false, false),
            new WorkoutScheduleDay(today, true, true),
            new WorkoutScheduleDay(today.AddDays(1), true, true)
        };
        var result = WorkoutConsistencyCalculator.Consistency(Dates(today.AddDays(-3)), schedule, today);
        Assert.Equal(1, result.Completed);
        Assert.Equal(2, result.Eligible);
        Assert.Equal(50, result.Percent);
    }

    [Fact]
    public void First_date_reaching_streak_returns_the_milestone_training_day()
    {
        var start = new DateOnly(2026, 4, 6);
        var schedule = TrainingDays(start, start.AddDays(2)).Values.ToArray();
        var reached = WorkoutConsistencyCalculator.FirstDateReachingStreak(
            Dates(start, start.AddDays(1), start.AddDays(2)),
            schedule,
            3,
            start.AddDays(2));
        Assert.Equal(start.AddDays(2), reached);
    }

    [Fact]
    public void Week_starts_on_monday_and_sunday_is_day_seven()
    {
        Assert.Equal(new DateOnly(2026, 12, 21), WorkoutWeek.Start(new DateOnly(2026, 12, 26)));
        Assert.Equal(new DateOnly(2026, 12, 28), WorkoutWeek.NextMonday(new DateOnly(2026, 12, 26)));
        Assert.Equal(7, WorkoutWeek.DayNumber(new DateOnly(2026, 12, 27)));
        Assert.Equal(1, WorkoutWeek.DayNumber(new DateOnly(2026, 12, 28)));
    }

    private static Dictionary<DateOnly, WorkoutScheduleDay> TrainingDays(DateOnly start, DateOnly end)
    {
        var schedule = new Dictionary<DateOnly, WorkoutScheduleDay>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            schedule[date] = new WorkoutScheduleDay(date, true, true);
        }

        return schedule;
    }

    private static HashSet<DateOnly> Dates(params DateOnly[] dates) => dates.ToHashSet();
}
