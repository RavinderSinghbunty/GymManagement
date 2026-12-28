using GymManagement.Application.Common;
using GymManagement.Application.Exercises;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class ExerciseService : IExerciseService
{
    private readonly GymDbContext _dbContext;

    public ExerciseService(GymDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<ExerciseResponse>> ListAsync(ExerciseListQuery query, CancellationToken cancellationToken)
    {
        ExerciseValidator.ValidateQuery(query);
        var exercises = _dbContext.Exercises.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            exercises = exercises.Where(x => x.Name.Contains(search) || x.Description.Contains(search));
        }

        if (query.MuscleGroup.HasValue)
        {
            exercises = exercises.Where(x => x.PrimaryMuscleGroup == query.MuscleGroup.Value);
        }

        if (query.Category.HasValue)
        {
            exercises = exercises.Where(x => x.Category == query.Category.Value);
        }

        if (query.Difficulty.HasValue)
        {
            exercises = exercises.Where(x => x.Difficulty == query.Difficulty.Value);
        }

        if (query.IsActive.HasValue)
        {
            exercises = exercises.Where(x => x.IsActive == query.IsActive.Value);
        }

        var totalCount = await exercises.CountAsync(cancellationToken);
        var items = await exercises
            .OrderBy(x => x.Name)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var referenced = await ReferencedIdsAsync(items.Select(x => x.Id), cancellationToken);

        return new PagedResult<ExerciseResponse>
        {
            Items = items.Select(x => Map(x, referenced.Contains(x.Id))).ToArray(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ExerciseResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var exercise = await _dbContext.Exercises.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The exercise was not found.");
        var referenced = await _dbContext.WorkoutDayExercises.AnyAsync(x => x.ExerciseId == id, cancellationToken);
        return Map(exercise, referenced);
    }

    public async Task<ExerciseResponse> CreateAsync(ExerciseUpsertRequest request, CancellationToken cancellationToken)
    {
        ExerciseValidator.Validate(request);
        await EnsureNameAvailableAsync(request.Name, null, cancellationToken);
        var now = DateTime.UtcNow;
        var exercise = new Exercise
        {
            Id = Guid.NewGuid(),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        Apply(exercise, request);
        _dbContext.Exercises.Add(exercise);
        await SaveAsync(cancellationToken);
        return Map(exercise, false);
    }

    public async Task<ExerciseResponse> UpdateAsync(Guid id, ExerciseUpsertRequest request, CancellationToken cancellationToken)
    {
        ExerciseValidator.Validate(request);
        var exercise = await _dbContext.Exercises.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The exercise was not found.");
        await EnsureNameAvailableAsync(request.Name, id, cancellationToken);
        Apply(exercise, request);
        exercise.UpdatedAtUtc = DateTime.UtcNow;
        await SaveAsync(cancellationToken);
        var referenced = await _dbContext.WorkoutDayExercises.AnyAsync(x => x.ExerciseId == id, cancellationToken);
        return Map(exercise, referenced);
    }

    public async Task<ExerciseResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var exercise = await _dbContext.Exercises.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The exercise was not found.");
        exercise.IsActive = isActive;
        exercise.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        var referenced = await _dbContext.WorkoutDayExercises.AnyAsync(x => x.ExerciseId == id, cancellationToken);
        return Map(exercise, referenced);
    }

    private async Task EnsureNameAvailableAsync(string name, Guid? currentId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var exists = await _dbContext.Exercises.AnyAsync(
            x => x.Name.ToLower() == normalized.ToLower() && (!currentId.HasValue || x.Id != currentId.Value),
            cancellationToken);
        if (exists)
        {
            throw new ConflictException("An exercise with this name already exists.");
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("An exercise with this name already exists.");
        }
    }

    private async Task<HashSet<Guid>> ReferencedIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var idList = ids.ToArray();
        if (idList.Length == 0)
        {
            return [];
        }

        var referenced = await _dbContext.WorkoutDayExercises.AsNoTracking()
            .Where(x => idList.Contains(x.ExerciseId))
            .Select(x => x.ExerciseId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return referenced.ToHashSet();
    }

    private static void Apply(Exercise exercise, ExerciseUpsertRequest request)
    {
        exercise.Name = request.Name.Trim();
        exercise.Description = request.Description.Trim();
        exercise.PrimaryMuscleGroup = request.PrimaryMuscleGroup;
        exercise.SecondaryMuscleGroups = SerializeSecondary(request.SecondaryMuscleGroups);
        exercise.Category = request.Category;
        exercise.Equipment = request.Equipment;
        exercise.Difficulty = request.Difficulty;
        exercise.Instructions = request.Instructions.Trim();
        exercise.BreathingGuidance = Normalize(request.BreathingGuidance);
        exercise.SafetyNotes = Normalize(request.SafetyNotes);
        exercise.ImageUrl = Normalize(request.ImageUrl);
        exercise.VideoUrl = Normalize(request.VideoUrl);
    }

    internal static ExerciseResponse Map(Exercise exercise, bool referenced) => new()
    {
        Id = exercise.Id,
        Name = exercise.Name,
        Description = exercise.Description,
        PrimaryMuscleGroup = exercise.PrimaryMuscleGroup,
        SecondaryMuscleGroups = ParseSecondary(exercise.SecondaryMuscleGroups),
        Category = exercise.Category,
        Equipment = exercise.Equipment,
        Difficulty = exercise.Difficulty,
        Instructions = exercise.Instructions,
        BreathingGuidance = exercise.BreathingGuidance,
        SafetyNotes = exercise.SafetyNotes,
        ImageUrl = exercise.ImageUrl,
        VideoUrl = exercise.VideoUrl,
        IsActive = exercise.IsActive,
        IsReferenced = referenced,
        CreatedAtUtc = exercise.CreatedAtUtc,
        UpdatedAtUtc = exercise.UpdatedAtUtc
    };

    private static string? SerializeSecondary(IReadOnlyList<MuscleGroup> groups) =>
        groups.Count == 0 ? null : string.Join(',', groups.Distinct().Select(x => x.ToString()));

    private static IReadOnlyList<MuscleGroup> ParseSecondary(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => Enum.Parse<MuscleGroup>(x))
                .ToArray();

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
