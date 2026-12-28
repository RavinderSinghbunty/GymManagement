using GymManagement.Application.Common;
using GymManagement.Domain;
using GymManagement.Domain.Engagement;

namespace GymManagement.Application.Engagement;

public static class EngagementValidator
{
    public static (int Year, int Month) ResolveMonth(int? year, int? month, bool allowFuture)
    {
        var today = GymTimeZone.Today();
        var resolvedYear = year ?? today.Year;
        var resolvedMonth = month ?? today.Month;
        var errors = new Dictionary<string, string[]>();

        if (resolvedYear is < 2000 or > 2100)
        {
            errors["year"] = ["Year is invalid."];
        }

        if (resolvedMonth is < 1 or > 12)
        {
            errors["month"] = ["Month must be between 1 and 12."];
        }

        if (errors.Count == 0 && !allowFuture)
        {
            var requested = new DateOnly(resolvedYear, resolvedMonth, 1);
            var current = new DateOnly(today.Year, today.Month, 1);
            if (requested > current)
            {
                errors["month"] = ["Future months are not available."];
            }
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The month selection is invalid.", errors);
        }

        return (resolvedYear, resolvedMonth);
    }

    public static void ValidateAdminQuery(AdminEngagementQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        if (query.Page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (query.PageSize is < 1 or > 100)
        {
            errors["pageSize"] = ["Page size must be between 1 and 100."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The engagement query is invalid.", errors);
        }

        ResolveMonth(query.Year, query.Month, allowFuture: false);
    }

    public static void ValidateGoalTarget(int targetDays)
    {
        if (!MonthlyGoalCalculator.IsValidTarget(targetDays))
        {
            throw new AppValidationException(
                "The attendance settings are invalid.",
                new Dictionary<string, string[]>
                {
                    ["monthlyAttendanceGoalDays"] = ["Monthly attendance goal must be between 1 and 31 days."]
                });
        }
    }
}
