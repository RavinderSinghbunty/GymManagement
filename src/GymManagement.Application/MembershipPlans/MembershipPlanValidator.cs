using GymManagement.Application.Common;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.MembershipPlans;

public static class MembershipPlanValidator
{
    public static void Validate(MembershipPlanUpsertRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length is < 2 or > 100)
        {
            errors["name"] = ["Plan name must be between 2 and 100 characters."];
        }

        if (!string.IsNullOrWhiteSpace(request.Description) && request.Description.Trim().Length > 400)
        {
            errors["description"] = ["Description cannot exceed 400 characters."];
        }

        if (!Enum.IsDefined(request.DurationUnit) || request.DurationUnit == 0)
        {
            errors["durationUnit"] = ["Duration unit must be Days or Months."];
        }
        else if (request.DurationUnit == DurationUnit.Days && request.DurationValue is < 1 or > 3650)
        {
            errors["durationValue"] = ["Duration in days must be between 1 and 3650."];
        }
        else if (request.DurationUnit == DurationUnit.Months && request.DurationValue is < 1 or > 120)
        {
            errors["durationValue"] = ["Duration in months must be between 1 and 120."];
        }
        else if (request.DurationValue < 1)
        {
            errors["durationValue"] = ["Duration must be at least 1."];
        }

        if (request.Price <= 0 || request.Price > 9_999_999.99m || decimal.Round(request.Price, 2) != request.Price)
        {
            errors["price"] = ["Price must be a positive INR amount with at most 2 decimal places."];
        }

        if (!Enum.IsDefined(request.Status) || request.Status == 0)
        {
            errors["status"] = ["Plan status is invalid."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The membership plan details are invalid.", errors);
        }
    }

    public static void ValidateQuery(MembershipPlanListQuery query)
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

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
        {
            errors["status"] = ["Plan status is invalid."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The membership plan list query is invalid.", errors);
        }
    }
}
