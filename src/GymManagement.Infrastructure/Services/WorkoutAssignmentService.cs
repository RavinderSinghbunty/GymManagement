using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Workouts;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class WorkoutAssignmentService : IWorkoutAssignmentService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;

    public WorkoutAssignmentService(GymDbContext dbContext, ICurrentMemberDeviceAccessor currentDevice)
    {
        _dbContext = dbContext;
        _currentDevice = currentDevice;
    }

    public async Task<PagedResult<WorkoutAssignmentResponse>> ListAsync(WorkoutAssignmentListQuery query, CancellationToken cancellationToken)
    {
        WorkoutAssignmentValidator.ValidateQuery(query);
        var assignments = Query();
        if (query.MemberId.HasValue)
        {
            assignments = assignments.Where(x => x.MemberId == query.MemberId.Value);
        }

        if (query.Status.HasValue)
        {
            assignments = assignments.Where(x => x.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            assignments = assignments.Where(x =>
                x.Member.FullName.Contains(search) ||
                x.Member.MemberCode.Contains(search) ||
                x.WorkoutPlan.Name.Contains(search));
        }

        var totalCount = await assignments.CountAsync(cancellationToken);
        var items = await assignments
            .OrderByDescending(x => x.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<WorkoutAssignmentResponse>
        {
            Items = items.Select(Map).ToArray(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<WorkoutAssignmentResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var assignment = await Query().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The workout assignment was not found.");
        return Map(assignment);
    }

    public async Task<MemberWorkoutAssignmentHistoryResponse> GetMemberHistoryAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Members.AnyAsync(x => x.Id == memberId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("The member was not found.");
        }

        var history = await Query()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return new MemberWorkoutAssignmentHistoryResponse
        {
            Current = history.Where(x => x.Status == WorkoutAssignmentStatus.Active).Select(Map).FirstOrDefault(),
            History = history.Select(Map).ToArray()
        };
    }

    public async Task<WorkoutAssignmentResponse> AssignAsync(AssignWorkoutPlanRequest request, CancellationToken cancellationToken)
    {
        WorkoutAssignmentValidator.ValidateAssign(request);
        return await ExecuteLockedAsync(request.MemberId, async () =>
        {
            var member = await _dbContext.Members.FirstOrDefaultAsync(x => x.Id == request.MemberId, cancellationToken)
                ?? throw new NotFoundException("The member was not found.");
            if (member.AccountStatus != MemberAccountStatus.Active)
            {
                throw new ConflictException("Only active members can receive a workout plan.");
            }

            var plan = await _dbContext.WorkoutPlans
                .Include(x => x.Versions)
                .FirstOrDefaultAsync(x => x.Id == request.WorkoutPlanId, cancellationToken)
                ?? throw new NotFoundException("The workout plan was not found.");
            var version = plan.Versions.SingleOrDefault(x => x.Status == WorkoutPlanVersionStatus.Active);
            if (plan.Status != WorkoutPlanStatus.Active || version is null)
            {
                throw new ConflictException("Only an active workout plan version can be assigned.");
            }

            var current = await _dbContext.MemberWorkoutAssignments
                .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.Status == WorkoutAssignmentStatus.Active, cancellationToken);
            if (current is not null)
            {
                if (!request.ReplaceExisting)
                {
                    throw new ConflictException("This member already has an active workout plan. End or replace the current assignment first.");
                }

                current.Status = WorkoutAssignmentStatus.Ended;
                current.EndedAtUtc = DateTime.UtcNow;
            }

            var assignment = new MemberWorkoutAssignment
            {
                Id = Guid.NewGuid(),
                MemberId = member.Id,
                WorkoutPlanId = plan.Id,
                WorkoutPlanVersionId = version.Id,
                StartDate = request.StartDate,
                PlannedEndDate = request.PlannedEndDate,
                Status = WorkoutAssignmentStatus.Active,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                CreatedAtUtc = DateTime.UtcNow
            };
            _dbContext.MemberWorkoutAssignments.Add(assignment);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("This member already has an active workout plan.");
            }

            assignment.Member = member;
            assignment.WorkoutPlan = plan;
            assignment.WorkoutPlanVersion = version;
            return Map(assignment);
        }, cancellationToken);
    }

    public async Task<WorkoutAssignmentResponse> EndAsync(Guid id, EndWorkoutAssignmentRequest request, CancellationToken cancellationToken)
    {
        WorkoutAssignmentValidator.ValidateEnd(request);
        var assignment = await _dbContext.MemberWorkoutAssignments
            .Include(x => x.Member)
            .Include(x => x.WorkoutPlan)
            .Include(x => x.WorkoutPlanVersion)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The workout assignment was not found.");
        if (assignment.Status != WorkoutAssignmentStatus.Active)
        {
            throw new ConflictException("This assignment has already ended.");
        }

        assignment.Status = WorkoutAssignmentStatus.Ended;
        assignment.EndedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Notes))
        {
            assignment.Notes = request.Notes.Trim();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Map(assignment);
    }

    public async Task<MemberAssignedWorkoutResponse> GetCurrentForAuthenticatedMemberAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var assignment = await Query()
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.Status == WorkoutAssignmentStatus.Active, cancellationToken);
        if (assignment is null)
        {
            return new MemberAssignedWorkoutResponse();
        }

        var version = await _dbContext.WorkoutPlanVersions.AsNoTracking()
            .Include(x => x.Days)
            .ThenInclude(x => x.Exercises)
            .ThenInclude(x => x.Exercise)
            .FirstAsync(x => x.Id == assignment.WorkoutPlanVersionId, cancellationToken);
        var plan = WorkoutPlanService.MapVersion(version);
        var todayNumber = WorkoutAssignmentValidator.TodayDayNumber();
        return new MemberAssignedWorkoutResponse
        {
            Assignment = Map(assignment),
            Plan = plan,
            Today = plan.Days.FirstOrDefault(x => x.DayNumber == todayNumber)
        };
    }

    private IQueryable<MemberWorkoutAssignment> Query() =>
        _dbContext.MemberWorkoutAssignments.AsNoTracking()
            .Include(x => x.Member)
            .Include(x => x.WorkoutPlan)
            .Include(x => x.WorkoutPlanVersion);

    private async Task<T> ExecuteLockedAsync<T>(Guid memberId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM dbo.Members WITH (UPDLOCK, ROWLOCK) WHERE Id = {memberId}",
                cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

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

    private static WorkoutAssignmentResponse Map(MemberWorkoutAssignment assignment) => new()
    {
        Id = assignment.Id,
        MemberId = assignment.MemberId,
        MemberCode = assignment.Member.MemberCode,
        MemberName = assignment.Member.FullName,
        WorkoutPlanId = assignment.WorkoutPlanId,
        WorkoutPlanVersionId = assignment.WorkoutPlanVersionId,
        PlanName = assignment.WorkoutPlanVersion.Name,
        VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
        StartDate = assignment.StartDate,
        PlannedEndDate = assignment.PlannedEndDate,
        Status = assignment.Status,
        Notes = assignment.Notes,
        CreatedAtUtc = assignment.CreatedAtUtc,
        EndedAtUtc = assignment.EndedAtUtc
    };
}
