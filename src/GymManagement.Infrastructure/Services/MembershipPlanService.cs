using GymManagement.Application.Common;
using GymManagement.Application.MembershipPlans;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class MembershipPlanService : IMembershipPlanService
{
    private readonly GymDbContext _dbContext;

    public MembershipPlanService(GymDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<MembershipPlanResponse>> ListAsync(MembershipPlanListQuery query, CancellationToken cancellationToken)
    {
        MembershipPlanValidator.ValidateQuery(query);

        var plans = _dbContext.MembershipPlans.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            plans = plans.Where(x => x.Name.Contains(search) || (x.Description != null && x.Description.Contains(search)));
        }

        if (query.Status.HasValue)
        {
            plans = plans.Where(x => x.Status == query.Status.Value);
        }

        var totalCount = await plans.CountAsync(cancellationToken);
        var items = await plans
            .OrderBy(x => x.Name)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<MembershipPlanResponse>
        {
            Items = items.Select(Map).ToArray(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<MembershipPlanResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var plan = await _dbContext.MembershipPlans.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The membership plan was not found.");
        return Map(plan);
    }

    public async Task<MembershipPlanResponse> CreateAsync(MembershipPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        MembershipPlanValidator.Validate(request);
        await EnsureNameAvailableAsync(request.Name, null, cancellationToken);

        var now = DateTime.UtcNow;
        var plan = new MembershipPlan
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Description = NormalizeOptional(request.Description),
            DurationValue = request.DurationValue,
            DurationUnit = request.DurationUnit,
            Price = decimal.Round(request.Price, 2),
            Status = request.Status,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _dbContext.MembershipPlans.Add(plan);
        await SavePlanAsync(cancellationToken);
        return Map(plan);
    }

    public async Task<MembershipPlanResponse> UpdateAsync(Guid id, MembershipPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        MembershipPlanValidator.Validate(request);
        var plan = await _dbContext.MembershipPlans.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The membership plan was not found.");

        await EnsureNameAvailableAsync(request.Name, id, cancellationToken);

        plan.Name = request.Name.Trim();
        plan.Description = NormalizeOptional(request.Description);
        plan.DurationValue = request.DurationValue;
        plan.DurationUnit = request.DurationUnit;
        plan.Price = decimal.Round(request.Price, 2);
        plan.Status = request.Status;
        plan.UpdatedAtUtc = DateTime.UtcNow;

        await SavePlanAsync(cancellationToken);
        return Map(plan);
    }

    public async Task<MembershipPlanResponse> SetStatusAsync(Guid id, MembershipPlanStatus status, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(status) || status == 0)
        {
            throw new AppValidationException("Plan status is invalid.");
        }

        var plan = await _dbContext.MembershipPlans.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The membership plan was not found.");

        plan.Status = status;
        plan.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Map(plan);
    }

    private async Task EnsureNameAvailableAsync(string name, Guid? currentId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var exists = await _dbContext.MembershipPlans.AnyAsync(
            x => x.Name == normalized && (!currentId.HasValue || x.Id != currentId.Value),
            cancellationToken);
        if (exists)
        {
            throw new ConflictException("A membership plan with this name already exists.");
        }
    }

    private async Task SavePlanAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("A membership plan with this name already exists.");
        }
    }

    private static MembershipPlanResponse Map(MembershipPlan plan) => new()
    {
        Id = plan.Id,
        Name = plan.Name,
        Description = plan.Description,
        DurationValue = plan.DurationValue,
        DurationUnit = plan.DurationUnit,
        Price = plan.Price,
        Status = plan.Status,
        CreatedAtUtc = plan.CreatedAtUtc,
        UpdatedAtUtc = plan.UpdatedAtUtc
    };

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
