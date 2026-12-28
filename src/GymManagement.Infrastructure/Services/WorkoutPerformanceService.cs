using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Performance;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class WorkoutPerformanceService : IWorkoutPerformanceService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;

    public WorkoutPerformanceService(GymDbContext dbContext, ICurrentMemberDeviceAccessor currentDevice)
    {
        _dbContext = dbContext;
        _currentDevice = currentDevice;
    }

    public async Task<PagedResult<WorkoutPerformanceExerciseListItemResponse>> GetExercisesAsync(
        WorkoutPerformanceExerciseListQuery query,
        CancellationToken cancellationToken)
    {
        WorkoutPerformanceValidator.ValidateExerciseList(query);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var items = await LoadExerciseSummariesAsync(member.Id, cancellationToken);
        var pageItems = items
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToArray();

        return new PagedResult<WorkoutPerformanceExerciseListItemResponse>
        {
            Items = pageItems,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = items.Count
        };
    }

    public async Task<WorkoutPerformanceDetailResponse> GetExerciseAsync(
        Guid exerciseId,
        WorkoutPerformanceDetailQuery query,
        CancellationToken cancellationToken)
    {
        var range = WorkoutPerformanceValidator.ValidateDetail(query);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var allSets = await LoadQualifyingSetsAsync(member.Id, exerciseId, from: null, to: null, query.TargetType, cancellationToken);
        if (allSets.Count == 0)
        {
            throw new NotFoundException("The exercise performance history was not found.");
        }

        var rangedSets = range.AllHistory
            ? allSets.Where(x => x.WorkoutDate <= range.To).ToList()
            : await LoadQualifyingSetsAsync(member.Id, exerciseId, range.From, range.To, query.TargetType, cancellationToken);
        var availableTypes = allSets.Select(x => x.TargetType).Distinct().OrderBy(x => x).ToArray();
        var seriesTypes = query.TargetType.HasValue
            ? availableTypes.Where(type => type == query.TargetType.Value).ToArray()
            : availableTypes;
        var displayName = allSets
            .OrderByDescending(x => x.WorkoutDate)
            .ThenBy(x => x.TargetType)
            .ThenBy(x => x.SessionId)
            .ThenByDescending(x => x.SetNumber)
            .Select(x => x.ExerciseName)
            .First();

        var series = seriesTypes.Select(type =>
        {
            var typedAll = allSets.Where(x => x.TargetType == type).Select(x => x.Sample).ToArray();
            var typedRange = rangedSets.Where(x => x.TargetType == type).Select(x => x.Sample).ToArray();
            var metric = range.Metric ?? WorkoutPerformanceCalculator.DefaultMetric(type, typedRange.Length > 0 ? typedRange : typedAll);
            return new WorkoutPerformanceSeriesResponse
            {
                TargetType = type,
                Metric = metric,
                Records = WorkoutPerformanceCalculator.RecordsFor(typedAll, type).Select(MapRecord).ToArray(),
                ChartPoints = WorkoutPerformanceCalculator.ChartPoints(typedRange, type, metric).Select(MapPoint).ToArray()
            };
        }).ToArray();

        var historySource = rangedSets
            .GroupBy(x => new { x.SessionId, x.TargetType })
            .Select(group => group.OrderByDescending(x => x.WorkoutDate).First())
            .OrderByDescending(x => x.WorkoutDate)
            .ThenBy(x => x.TargetType)
            .ThenBy(x => x.SessionId)
            .ToArray();
        var historyItems = historySource
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(item => new WorkoutPerformanceSessionHistoryItemResponse
            {
                SessionId = item.SessionId,
                WorkoutDate = item.WorkoutDate,
                ExerciseName = item.ExerciseName,
                PlanName = item.PlanName,
                VersionNumber = item.VersionNumber,
                WorkoutTitle = item.WorkoutTitle,
                TargetType = item.TargetType,
                TargetSets = item.TargetSets,
                TargetRepetitions = item.TargetRepetitions,
                TargetDurationSeconds = item.TargetDurationSeconds,
                Sets = rangedSets
                    .Where(x => x.SessionId == item.SessionId && x.TargetType == item.TargetType)
                    .OrderBy(x => x.SetNumber)
                    .Select(x => new WorkoutPerformanceSetResponse
                    {
                        SetNumber = x.SetNumber,
                        ActualRepetitions = x.ActualRepetitions,
                        ActualDurationSeconds = x.ActualDurationSeconds,
                        WeightKg = x.WeightKg
                    })
                    .ToArray()
            })
            .ToArray();

        var from = range.AllHistory
            ? allSets.Min(x => x.WorkoutDate)
            : range.From ?? range.To;

        return new WorkoutPerformanceDetailResponse
        {
            ExerciseId = exerciseId,
            DisplayName = displayName,
            AvailableTargetTypes = availableTypes,
            From = from,
            To = range.To,
            Range = range.Range,
            Series = series,
            History = new PagedResult<WorkoutPerformanceSessionHistoryItemResponse>
            {
                Items = historyItems,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = historySource.Length
            }
        };
    }

    public async Task<WorkoutPerformanceSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var recentSessions = await FullyCompletedSessions(member.Id)
            .OrderByDescending(x => x.WorkoutDate)
            .ThenByDescending(x => x.CompletedAtUtc)
            .Take(5)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        if (recentSessions.Count == 0)
        {
            return new WorkoutPerformanceSummaryResponse();
        }

        var recentSets = await LoadQualifyingSetsForSessionsAsync(member.Id, recentSessions, cancellationToken);
        var recentExercises = recentSets
            .GroupBy(x => x.ExerciseId)
            .Select(group => BuildExerciseSummary(group.Key, group.ToArray()))
            .OrderByDescending(x => x.LastPerformedDate)
            .ThenBy(x => x.DisplayName)
            .ToArray();

        var records = new List<WorkoutPersonalRecordResponse>();
        foreach (var exercise in recentExercises)
        {
            var exerciseSets = await LoadQualifyingSetsAsync(member.Id, exercise.ExerciseId, null, null, null, cancellationToken);
            foreach (var type in exercise.AvailableTargetTypes)
            {
                records.AddRange(WorkoutPerformanceCalculator.RecordsFor(
                    exerciseSets.Where(x => x.TargetType == type).Select(x => x.Sample),
                    type).Select(MapRecord));
            }
        }

        return new WorkoutPerformanceSummaryResponse
        {
            RecentlyPerformedExercises = recentExercises,
            RecentHighlights = recentExercises
                .Where(x => x.LastHighlight is not null)
                .Select(x => x.LastHighlight!)
                .ToArray(),
            PersonalRecords = records
        };
    }

    private async Task<IReadOnlyList<WorkoutPerformanceExerciseListItemResponse>> LoadExerciseSummariesAsync(
        Guid memberId,
        CancellationToken cancellationToken)
    {
        var occurrences = await QualifyingExerciseQuery(memberId)
            .Select(x => new
            {
                x.ExerciseId,
                x.ExerciseName,
                x.TargetType,
                x.WorkoutSession.WorkoutDate,
                SessionId = x.WorkoutSessionId
            })
            .ToListAsync(cancellationToken);

        if (occurrences.Count == 0)
        {
            return [];
        }

        var lastSessionIds = occurrences
            .GroupBy(x => x.ExerciseId)
            .Select(group => group
                .OrderByDescending(x => x.WorkoutDate)
                .ThenBy(x => x.TargetType)
                .ThenBy(x => x.SessionId)
                .First().SessionId)
            .Distinct()
            .ToArray();
        var lastSets = await LoadQualifyingSetsForSessionsAsync(memberId, lastSessionIds, cancellationToken);

        return occurrences
            .GroupBy(x => x.ExerciseId)
            .Select(group => BuildExerciseSummary(
                group.Key,
                lastSets.Where(x => x.ExerciseId == group.Key).ToArray(),
                group.Max(x => x.WorkoutDate),
                group.OrderByDescending(x => x.WorkoutDate)
                    .ThenBy(x => x.TargetType)
                    .ThenBy(x => x.SessionId)
                    .Select(x => x.ExerciseName)
                    .First(),
                group.Select(x => x.TargetType).Distinct().OrderBy(x => x).ToArray()))
            .OrderByDescending(x => x.LastPerformedDate)
            .ThenBy(x => x.DisplayName)
            .ToArray();
    }

    private static WorkoutPerformanceExerciseListItemResponse BuildExerciseSummary(
        Guid exerciseId,
        IReadOnlyList<QualifyingSetRow> lastSets)
    {
        var lastDate = lastSets.Count > 0 ? lastSets.Max(x => x.WorkoutDate) : DateOnly.MinValue;
        var displayName = lastSets
            .OrderByDescending(x => x.WorkoutDate)
            .ThenBy(x => x.TargetType)
            .ThenBy(x => x.SessionId)
            .Select(x => x.ExerciseName)
            .FirstOrDefault() ?? string.Empty;
        var types = lastSets.Select(x => x.TargetType).Distinct().OrderBy(x => x).ToArray();
        return BuildExerciseSummary(exerciseId, lastSets, lastDate, displayName, types);
    }

    private static WorkoutPerformanceExerciseListItemResponse BuildExerciseSummary(
        Guid exerciseId,
        IReadOnlyList<QualifyingSetRow> lastSets,
        DateOnly lastDate,
        string displayName,
        IReadOnlyList<ExerciseTargetType> types)
    {
        var latest = lastSets.Where(x => x.WorkoutDate == lastDate).ToArray();
        var highlightType = latest
            .Select(x => x.TargetType)
            .Distinct()
            .OrderBy(x => x)
            .FirstOrDefault();
        var highlight = WorkoutPerformanceCalculator.BestHighlightSet(
            latest.Where(x => x.TargetType == highlightType).Select(x => x.Sample),
            highlightType);

        return new WorkoutPerformanceExerciseListItemResponse
        {
            ExerciseId = exerciseId,
            DisplayName = displayName,
            AvailableTargetTypes = types,
            LastPerformedDate = lastDate,
            LastHighlight = highlight is null
                ? null
                : new WorkoutPerformanceHighlightResponse
                {
                    TargetType = highlight.TargetType,
                    ActualRepetitions = highlight.ActualRepetitions,
                    ActualDurationSeconds = highlight.ActualDurationSeconds,
                    WeightKg = highlight.WeightKg,
                    WorkoutDate = highlight.WorkoutDate,
                    SessionId = highlight.SessionId
                }
        };
    }

    private async Task<List<QualifyingSetRow>> LoadQualifyingSetsAsync(
        Guid memberId,
        Guid exerciseId,
        DateOnly? from,
        DateOnly? to,
        ExerciseTargetType? targetType,
        CancellationToken cancellationToken)
    {
        var sessions = FullyCompletedSessions(memberId);
        if (from.HasValue)
        {
            sessions = sessions.Where(x => x.WorkoutDate >= from.Value);
        }

        if (to.HasValue)
        {
            sessions = sessions.Where(x => x.WorkoutDate <= to.Value);
        }

        var query =
            from session in sessions
            from exercise in session.Exercises
            where exercise.ExerciseId == exerciseId && exercise.Status == WorkoutSessionExerciseStatus.Completed
            from set in exercise.Sets
            where set.IsCompleted
            select new { session, exercise, set };

        if (targetType.HasValue)
        {
            query = query.Where(x => x.exercise.TargetType == targetType.Value);
        }

        return await query
            .OrderBy(x => x.session.WorkoutDate)
            .ThenBy(x => x.session.Id)
            .ThenBy(x => x.exercise.TargetType)
            .ThenBy(x => x.set.SetNumber)
            .Select(x => new QualifyingSetRow(
                x.exercise.ExerciseId,
                x.session.Id,
                x.session.WorkoutDate,
                x.session.PlanName,
                x.session.VersionNumber,
                x.session.WorkoutTitle,
                x.exercise.ExerciseName,
                x.exercise.TargetType,
                x.exercise.TargetSets,
                x.exercise.TargetRepetitions,
                x.exercise.TargetDurationSeconds,
                x.set.SetNumber,
                x.set.ActualRepetitions,
                x.set.ActualDurationSeconds,
                x.set.WeightKg))
            .ToListAsync(cancellationToken);
    }

    private async Task<List<QualifyingSetRow>> LoadQualifyingSetsForSessionsAsync(
        Guid memberId,
        IReadOnlyCollection<Guid> sessionIds,
        CancellationToken cancellationToken)
    {
        if (sessionIds.Count == 0)
        {
            return [];
        }

        return await (
            from session in FullyCompletedSessions(memberId)
            where sessionIds.Contains(session.Id)
            from exercise in session.Exercises
            where exercise.Status == WorkoutSessionExerciseStatus.Completed
            from set in exercise.Sets
            where set.IsCompleted
            orderby session.WorkoutDate, session.Id, exercise.TargetType, set.SetNumber
            select new QualifyingSetRow(
                exercise.ExerciseId,
                session.Id,
                session.WorkoutDate,
                session.PlanName,
                session.VersionNumber,
                session.WorkoutTitle,
                exercise.ExerciseName,
                exercise.TargetType,
                exercise.TargetSets,
                exercise.TargetRepetitions,
                exercise.TargetDurationSeconds,
                set.SetNumber,
                set.ActualRepetitions,
                set.ActualDurationSeconds,
                set.WeightKg))
            .ToListAsync(cancellationToken);
    }

    private IQueryable<WorkoutSessionExercise> QualifyingExerciseQuery(Guid memberId) =>
        FullyCompletedSessions(memberId)
            .SelectMany(session => session.Exercises)
            .Where(exercise =>
                exercise.Status == WorkoutSessionExerciseStatus.Completed
                && exercise.Sets.Any(set => set.IsCompleted));

    private IQueryable<WorkoutSession> FullyCompletedSessions(Guid memberId) =>
        _dbContext.WorkoutSessions.AsNoTracking()
            .Where(x =>
                x.MemberId == memberId
                && x.Status == WorkoutSessionStatus.Completed
                && x.Exercises.All(exercise => exercise.Status == WorkoutSessionExerciseStatus.Completed));

    private static WorkoutPersonalRecordResponse MapRecord(WorkoutPerformanceRecordResult record) => new()
    {
        MeasurementType = record.MeasurementType,
        Value = record.Value,
        Unit = record.Unit,
        WorkoutDate = record.WorkoutDate,
        ExerciseName = record.ExerciseName,
        SessionId = record.SessionId,
        SetNumber = record.SetNumber,
        TargetType = record.TargetType
    };

    private static WorkoutPerformanceChartPointResponse MapPoint(WorkoutPerformanceChartPoint point) => new()
    {
        WorkoutDate = point.WorkoutDate,
        SessionId = point.SessionId,
        Value = point.Value,
        Unit = point.Unit,
        TargetType = point.TargetType,
        Metric = point.Metric
    };

    private async Task<Member> LoadActiveMemberAsync(CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _currentDevice.MemberId, cancellationToken)
            ?? throw new UnauthorizedAppException("Device activation is required.");
        if (member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new UnauthorizedAppException("This member account is inactive.");
        }

        var deviceActive = await _dbContext.MemberDevices.AnyAsync(
            x => x.Id == _currentDevice.DeviceId && x.MemberId == member.Id && x.RevokedAtUtc == null,
            cancellationToken);
        if (!deviceActive)
        {
            throw new UnauthorizedAppException("Device activation is required.");
        }

        return member;
    }

    private sealed record QualifyingSetRow(
        Guid ExerciseId,
        Guid SessionId,
        DateOnly WorkoutDate,
        string PlanName,
        int VersionNumber,
        string WorkoutTitle,
        string ExerciseName,
        ExerciseTargetType TargetType,
        int TargetSets,
        int? TargetRepetitions,
        int? TargetDurationSeconds,
        int SetNumber,
        int? ActualRepetitions,
        int? ActualDurationSeconds,
        decimal? WeightKg)
    {
        public WorkoutPerformanceSetSample Sample => new(
            SessionId,
            WorkoutDate,
            ExerciseName,
            TargetType,
            SetNumber,
            ActualRepetitions,
            ActualDurationSeconds,
            WeightKg);
    }
}
