using GymManagement.Application.Common;
using GymManagement.Application.Workouts;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class WorkoutPlanService : IWorkoutPlanService
{
    private readonly GymDbContext _dbContext;

    public WorkoutPlanService(GymDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<WorkoutPlanListItemResponse>> ListAsync(WorkoutPlanListQuery query, CancellationToken cancellationToken)
    {
        WorkoutPlanValidator.ValidateQuery(query);
        var plans = _dbContext.WorkoutPlans.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            plans = plans.Where(x => x.Name.Contains(search));
        }

        if (query.Status.HasValue)
        {
            plans = plans.Where(x => x.Status == query.Status.Value);
        }

        if (query.Difficulty.HasValue)
        {
            plans = plans.Where(x => x.Versions.Any(version =>
                version.VersionNumber == x.CurrentVersionNumber && version.Difficulty == query.Difficulty.Value));
        }

        var totalCount = await plans.CountAsync(cancellationToken);
        var items = await plans
            .OrderBy(x => x.Name)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new WorkoutPlanListItemResponse
            {
                Id = x.Id,
                Name = x.Name,
                Status = x.Status,
                CurrentVersionNumber = x.CurrentVersionNumber,
                CurrentVersionStatus = x.Versions
                    .Where(version => version.VersionNumber == x.CurrentVersionNumber)
                    .Select(version => (WorkoutPlanVersionStatus?)version.Status)
                    .FirstOrDefault(),
                Difficulty = x.Versions
                    .Where(version => version.VersionNumber == x.CurrentVersionNumber)
                    .Select(version => (DifficultyLevel?)version.Difficulty)
                    .FirstOrDefault(),
                Objective = x.Versions
                    .Where(version => version.VersionNumber == x.CurrentVersionNumber)
                    .Select(version => (WorkoutObjective?)version.Objective)
                    .FirstOrDefault(),
                ActiveAssignmentCount = x.Assignments.Count(assignment => assignment.Status == WorkoutAssignmentStatus.Active),
                UpdatedAtUtc = x.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<WorkoutPlanListItemResponse>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<WorkoutPlanDetailsResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var plan = await LoadPlanAsync(id, cancellationToken);
        return MapDetails(plan);
    }

    public async Task<WorkoutPlanVersionResponse> GetVersionAsync(Guid planId, Guid versionId, CancellationToken cancellationToken)
    {
        var version = await VersionQuery()
            .FirstOrDefaultAsync(x => x.Id == versionId && x.WorkoutPlanId == planId, cancellationToken)
            ?? throw new NotFoundException("The workout plan version was not found.");
        return MapVersion(version);
    }

    public async Task<WorkoutPlanDetailsResponse> CreateDraftAsync(WorkoutPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        var days = NormalizeDays(request.Days);
        request.Days = days;
        WorkoutPlanValidator.Validate(request, requireCompleteStructure: false);
        await EnsureNameAvailableAsync(request.Name, null, cancellationToken);
        await EnsureExercisesExistAsync(days, requireActive: true, cancellationToken);

        var now = DateTime.UtcNow;
        var plan = new WorkoutPlan
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Status = WorkoutPlanStatus.Draft,
            CurrentVersionNumber = 1,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        var version = CreateVersion(plan.Id, 1, request, now);
        ReplaceDays(version, days);
        plan.Versions.Add(version);
        _dbContext.WorkoutPlans.Add(plan);
        await SavePlanAsync(cancellationToken);
        return await GetAsync(plan.Id, cancellationToken);
    }

    public async Task<WorkoutPlanDetailsResponse> UpdateDraftAsync(Guid id, WorkoutPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        var days = NormalizeDays(request.Days);
        request.Days = days;
        WorkoutPlanValidator.Validate(request, requireCompleteStructure: false);
        var plan = await LoadPlanForUpdateAsync(id, cancellationToken);
        var draft = plan.Versions.SingleOrDefault(x => x.Status == WorkoutPlanVersionStatus.Draft)
            ?? throw new ConflictException("Create a new version before editing an assigned or active plan.");
        await EnsureNameAvailableAsync(request.Name, id, cancellationToken);
        await EnsureExercisesExistAsync(days, requireActive: true, cancellationToken);

        plan.Name = request.Name.Trim();
        plan.UpdatedAtUtc = DateTime.UtcNow;
        ApplyVersion(draft, request);
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                ClearDraftExercises(draft);
                await _dbContext.SaveChangesAsync(cancellationToken);
                ReplaceDays(draft, days);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("The workout plan could not be saved because it conflicts with existing data.");
            }

            await transaction.CommitAsync(cancellationToken);
        });
        return await GetAsync(id, cancellationToken);
    }

    public async Task<WorkoutPlanDetailsResponse> CreateVersionAsync(Guid id, CancellationToken cancellationToken)
    {
        var plan = await LoadPlanForUpdateAsync(id, cancellationToken);
        if (plan.Versions.Any(x => x.Status == WorkoutPlanVersionStatus.Draft))
        {
            throw new ConflictException("A draft version already exists for this plan.");
        }

        var source = CurrentVersion(plan);
        var now = DateTime.UtcNow;
        var nextNumber = plan.Versions.Max(x => x.VersionNumber) + 1;
        var draft = new WorkoutPlanVersion
        {
            Id = Guid.NewGuid(),
            WorkoutPlanId = plan.Id,
            VersionNumber = nextNumber,
            Name = source.Name,
            Description = source.Description,
            Objective = source.Objective,
            Difficulty = source.Difficulty,
            DurationWeeks = source.DurationWeeks,
            WeeklyFrequency = source.WeeklyFrequency,
            Status = WorkoutPlanVersionStatus.Draft,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        foreach (var day in source.Days.OrderBy(x => x.DayNumber))
        {
            var copyDay = new WorkoutDay
            {
                Id = Guid.NewGuid(),
                DayNumber = day.DayNumber,
                Title = day.Title,
                Description = day.Description,
                DayType = day.DayType
            };
            foreach (var exercise in day.Exercises.OrderBy(x => x.DisplayOrder))
            {
                copyDay.Exercises.Add(new WorkoutDayExercise
                {
                    Id = Guid.NewGuid(),
                    ExerciseId = exercise.ExerciseId,
                    DisplayOrder = exercise.DisplayOrder,
                    Sets = exercise.Sets,
                    TargetType = exercise.TargetType,
                    TargetRepetitions = exercise.TargetRepetitions,
                    TargetDurationSeconds = exercise.TargetDurationSeconds,
                    RestSeconds = exercise.RestSeconds,
                    WeightGuidance = exercise.WeightGuidance,
                    Instructions = exercise.Instructions
                });
            }

            draft.Days.Add(copyDay);
            _dbContext.WorkoutDays.Add(copyDay);
            _dbContext.WorkoutDayExercises.AddRange(copyDay.Exercises);
        }

        plan.Versions.Add(draft);
        _dbContext.WorkoutPlanVersions.Add(draft);
        plan.CurrentVersionNumber = nextNumber;
        plan.UpdatedAtUtc = now;
        await SavePlanAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<WorkoutPlanDetailsResponse> ActivateAsync(Guid id, CancellationToken cancellationToken)
    {
        var plan = await LoadPlanForUpdateAsync(id, cancellationToken);
        var draft = plan.Versions.SingleOrDefault(x => x.Status == WorkoutPlanVersionStatus.Draft)
            ?? throw new ConflictException("There is no draft version to activate.");
        var request = ToRequest(draft);
        WorkoutPlanValidator.Validate(request, requireCompleteStructure: true);
        await EnsureExercisesExistAsync(request.Days, requireActive: true, cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var version in plan.Versions.Where(x => x.Status == WorkoutPlanVersionStatus.Active))
        {
            version.Status = WorkoutPlanVersionStatus.Superseded;
            version.UpdatedAtUtc = now;
        }

        draft.Status = WorkoutPlanVersionStatus.Active;
        draft.ActivatedAtUtc = now;
        draft.UpdatedAtUtc = now;
        plan.Status = WorkoutPlanStatus.Active;
        plan.CurrentVersionNumber = draft.VersionNumber;
        plan.Name = draft.Name;
        plan.UpdatedAtUtc = now;
        await SavePlanAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<WorkoutPlanDetailsResponse> DeactivateAsync(Guid id, CancellationToken cancellationToken)
    {
        var plan = await LoadPlanForUpdateAsync(id, cancellationToken);
        var now = DateTime.UtcNow;
        plan.Status = WorkoutPlanStatus.Inactive;
        plan.UpdatedAtUtc = now;
        foreach (var version in plan.Versions.Where(x => x.Status == WorkoutPlanVersionStatus.Active))
        {
            version.Status = WorkoutPlanVersionStatus.Inactive;
            version.UpdatedAtUtc = now;
        }

        await SavePlanAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    private async Task SavePlanAsync(CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("The workout plan could not be saved because it conflicts with existing data.");
            }

            await transaction.CommitAsync(cancellationToken);
        });
    }

    private async Task<WorkoutPlan> LoadPlanAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _dbContext.WorkoutPlans.AsNoTracking()
            .Include(x => x.Versions)
            .ThenInclude(x => x.Days)
            .ThenInclude(x => x.Exercises)
            .ThenInclude(x => x.Exercise)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The workout plan was not found.");
    }

    private async Task<WorkoutPlan> LoadPlanForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _dbContext.WorkoutPlans
            .Include(x => x.Versions)
            .ThenInclude(x => x.Days)
            .ThenInclude(x => x.Exercises)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The workout plan was not found.");
    }

    private IQueryable<WorkoutPlanVersion> VersionQuery() =>
        _dbContext.WorkoutPlanVersions.AsNoTracking()
            .Include(x => x.Days)
            .ThenInclude(x => x.Exercises)
            .ThenInclude(x => x.Exercise);

    private async Task EnsureNameAvailableAsync(string name, Guid? currentId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var exists = await _dbContext.WorkoutPlans.AnyAsync(
            x => x.Name.ToLower() == normalized.ToLower() && (!currentId.HasValue || x.Id != currentId.Value),
            cancellationToken);
        if (exists)
        {
            throw new ConflictException("A workout plan with this name already exists.");
        }
    }

    private async Task EnsureExercisesExistAsync(
        IReadOnlyList<WorkoutDayUpsertRequest> days,
        bool requireActive,
        CancellationToken cancellationToken)
    {
        var ids = days.SelectMany(x => x.Exercises).Select(x => x.ExerciseId).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        var exercises = await _dbContext.Exercises.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.IsActive, x.Name })
            .ToListAsync(cancellationToken);
        if (exercises.Count != ids.Length)
        {
            throw new AppValidationException(
                "The workout plan details are invalid.",
                new Dictionary<string, string[]> { ["exercises"] = ["One or more exercises were not found."] });
        }

        if (requireActive && exercises.Any(x => !x.IsActive))
        {
            throw new ConflictException("Inactive exercises cannot be added to a workout plan.");
        }
    }

    private static WorkoutPlanVersion CreateVersion(Guid planId, int versionNumber, WorkoutPlanUpsertRequest request, DateTime now)
    {
        var version = new WorkoutPlanVersion
        {
            Id = Guid.NewGuid(),
            WorkoutPlanId = planId,
            VersionNumber = versionNumber,
            Status = WorkoutPlanVersionStatus.Draft,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        ApplyVersion(version, request);
        return version;
    }

    private static void ApplyVersion(WorkoutPlanVersion version, WorkoutPlanUpsertRequest request)
    {
        version.Name = request.Name.Trim();
        version.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        version.Objective = request.Objective;
        version.Difficulty = request.Difficulty;
        version.DurationWeeks = request.DurationWeeks;
        version.WeeklyFrequency = request.WeeklyFrequency;
        version.UpdatedAtUtc = DateTime.UtcNow;
    }

    private void ClearDraftExercises(WorkoutPlanVersion version)
    {
        foreach (var day in version.Days)
        {
            if (day.Exercises.Count == 0)
            {
                continue;
            }

            _dbContext.WorkoutDayExercises.RemoveRange(day.Exercises);
            day.Exercises.Clear();
        }
    }

    private void ReplaceDays(WorkoutPlanVersion version, IReadOnlyList<WorkoutDayUpsertRequest> days)
    {
        var requestedDays = days.OrderBy(x => x.DayNumber).ToArray();
        var requestedNumbers = requestedDays.Select(x => x.DayNumber).ToHashSet();
        foreach (var removed in version.Days.Where(x => !requestedNumbers.Contains(x.DayNumber)).ToArray())
        {
            _dbContext.WorkoutDayExercises.RemoveRange(removed.Exercises);
            _dbContext.WorkoutDays.Remove(removed);
            version.Days.Remove(removed);
        }

        foreach (var day in requestedDays)
        {
            var entity = version.Days.FirstOrDefault(x => x.DayNumber == day.DayNumber);
            if (entity is null)
            {
                entity = new WorkoutDay
                {
                    Id = Guid.NewGuid(),
                    DayNumber = day.DayNumber
                };
                version.Days.Add(entity);
                _dbContext.WorkoutDays.Add(entity);
            }
            else if (entity.Exercises.Count > 0)
            {
                _dbContext.WorkoutDayExercises.RemoveRange(entity.Exercises);
                entity.Exercises.Clear();
            }

            entity.Title = string.IsNullOrWhiteSpace(day.Title) ? WorkoutPlanValidator.WeekdayName(day.DayNumber) : day.Title.Trim();
            entity.Description = string.IsNullOrWhiteSpace(day.Description) ? null : day.Description.Trim();
            entity.DayType = day.DayType;
            foreach (var exercise in day.Exercises.OrderBy(x => x.DisplayOrder))
            {
                var dayExercise = new WorkoutDayExercise
                {
                    Id = Guid.NewGuid(),
                    ExerciseId = exercise.ExerciseId,
                    DisplayOrder = exercise.DisplayOrder,
                    Sets = exercise.Sets,
                    TargetType = exercise.TargetType,
                    TargetRepetitions = exercise.TargetType == ExerciseTargetType.Repetitions ? exercise.TargetRepetitions : null,
                    TargetDurationSeconds = exercise.TargetType == ExerciseTargetType.Duration ? exercise.TargetDurationSeconds : null,
                    RestSeconds = exercise.RestSeconds,
                    WeightGuidance = string.IsNullOrWhiteSpace(exercise.WeightGuidance) ? null : exercise.WeightGuidance.Trim(),
                    Instructions = string.IsNullOrWhiteSpace(exercise.Instructions) ? null : exercise.Instructions.Trim()
                };
                entity.Exercises.Add(dayExercise);
                _dbContext.WorkoutDayExercises.Add(dayExercise);
            }
        }
    }

    private static IReadOnlyList<WorkoutDayUpsertRequest> NormalizeDays(IReadOnlyList<WorkoutDayUpsertRequest> days)
    {
        if (days.Count > 0)
        {
            return days;
        }

        return Enumerable.Range(1, 7).Select(day => new WorkoutDayUpsertRequest
        {
            DayNumber = day,
            Title = "Rest",
            DayType = WorkoutDayType.Rest
        }).ToArray();
    }

    private static WorkoutPlanVersion CurrentVersion(WorkoutPlan plan) =>
        plan.Versions.OrderByDescending(x => x.VersionNumber).First();

    private static WorkoutPlanUpsertRequest ToRequest(WorkoutPlanVersion version) => new()
    {
        Name = version.Name,
        Description = version.Description,
        Objective = version.Objective,
        Difficulty = version.Difficulty,
        DurationWeeks = version.DurationWeeks,
        WeeklyFrequency = version.WeeklyFrequency,
        Days = version.Days.Select(day => new WorkoutDayUpsertRequest
        {
            DayNumber = day.DayNumber,
            Title = day.Title,
            Description = day.Description,
            DayType = day.DayType,
            Exercises = day.Exercises.Select(exercise => new WorkoutDayExerciseUpsertRequest
            {
                ExerciseId = exercise.ExerciseId,
                DisplayOrder = exercise.DisplayOrder,
                Sets = exercise.Sets,
                TargetType = exercise.TargetType,
                TargetRepetitions = exercise.TargetRepetitions,
                TargetDurationSeconds = exercise.TargetDurationSeconds,
                RestSeconds = exercise.RestSeconds,
                WeightGuidance = exercise.WeightGuidance,
                Instructions = exercise.Instructions
            }).ToArray()
        }).ToArray()
    };

    private static WorkoutPlanDetailsResponse MapDetails(WorkoutPlan plan)
    {
        var draft = plan.Versions.SingleOrDefault(x => x.Status == WorkoutPlanVersionStatus.Draft);
        var active = plan.Versions.SingleOrDefault(x => x.Status == WorkoutPlanVersionStatus.Active);
        var display = draft ?? active ?? CurrentVersion(plan);
        return new WorkoutPlanDetailsResponse
        {
            Id = plan.Id,
            Name = plan.Name,
            Status = plan.Status,
            CurrentVersionNumber = plan.CurrentVersionNumber,
            DraftVersionId = draft?.Id,
            ActiveVersionId = active?.Id,
            CreatedAtUtc = plan.CreatedAtUtc,
            UpdatedAtUtc = plan.UpdatedAtUtc,
            Version = MapVersion(display),
            Versions = plan.Versions
                .OrderByDescending(x => x.VersionNumber)
                .Select(x => new WorkoutPlanVersionSummaryResponse
                {
                    Id = x.Id,
                    VersionNumber = x.VersionNumber,
                    Status = x.Status,
                    CreatedAtUtc = x.CreatedAtUtc,
                    ActivatedAtUtc = x.ActivatedAtUtc
                })
                .ToArray()
        };
    }

    internal static WorkoutPlanVersionResponse MapVersion(WorkoutPlanVersion version) => new()
    {
        Id = version.Id,
        WorkoutPlanId = version.WorkoutPlanId,
        VersionNumber = version.VersionNumber,
        Name = version.Name,
        Description = version.Description,
        Objective = version.Objective,
        Difficulty = version.Difficulty,
        DurationWeeks = version.DurationWeeks,
        WeeklyFrequency = version.WeeklyFrequency,
        Status = version.Status,
        CreatedAtUtc = version.CreatedAtUtc,
        UpdatedAtUtc = version.UpdatedAtUtc,
        ActivatedAtUtc = version.ActivatedAtUtc,
        Days = version.Days.OrderBy(x => x.DayNumber).Select(day => new WorkoutDayResponse
        {
            Id = day.Id,
            DayNumber = day.DayNumber,
            Weekday = WorkoutPlanValidator.WeekdayName(day.DayNumber),
            Title = day.Title,
            Description = day.Description,
            DayType = day.DayType,
            Exercises = day.Exercises.OrderBy(x => x.DisplayOrder).Select(exercise => new WorkoutDayExerciseResponse
            {
                Id = exercise.Id,
                ExerciseId = exercise.ExerciseId,
                ExerciseName = exercise.Exercise?.Name ?? string.Empty,
                ExerciseIsActive = exercise.Exercise?.IsActive ?? false,
                Instructions = exercise.Exercise?.Instructions ?? string.Empty,
                SafetyNotes = exercise.Exercise?.SafetyNotes,
                DisplayOrder = exercise.DisplayOrder,
                Sets = exercise.Sets,
                TargetType = exercise.TargetType,
                TargetRepetitions = exercise.TargetRepetitions,
                TargetDurationSeconds = exercise.TargetDurationSeconds,
                RestSeconds = exercise.RestSeconds,
                WeightGuidance = exercise.WeightGuidance,
                ExerciseInstructions = exercise.Instructions,
                ImageUrl = exercise.Exercise?.ImageUrl,
                VideoUrl = exercise.Exercise?.VideoUrl
            }).ToArray()
        }).ToArray()
    };
}
