using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Persistence;

internal static class GymDbContextExtensions
{
    /// <summary>
    /// Runs an action in a transaction that holds the member's row lock. Each attempt starts with an empty
    /// change tracker, so a retry neither reuses stale values nor repeats an earlier insert.
    /// </summary>
    public static Task<T> ExecuteMemberLockedAsync<T>(
        this GymDbContext dbContext,
        Guid memberId,
        Func<Task<T>> action,
        CancellationToken cancellationToken)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM dbo.Members WITH (UPDLOCK, ROWLOCK) WHERE Id = {memberId}",
                cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    /// <summary>Marks the member's QR code as revoked. The caller saves the change with its own.</summary>
    public static async Task RevokeQrCredentialAsync(this GymDbContext dbContext, Guid memberId, CancellationToken cancellationToken)
    {
        var active = await dbContext.MemberQrCredentials
            .Where(x => x.MemberId == memberId && x.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var credential in active)
        {
            credential.RevokedAtUtc = DateTime.UtcNow;
        }
    }

    // 2601: duplicate key in a unique index. 2627: unique constraint violation.
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
