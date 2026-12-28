using GymManagement.Application.Common;

namespace GymManagement.Application.Subscriptions;

public static class SubscriptionValidator
{
    public static void ValidateAssign(AssignSubscriptionRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.MembershipPlanId == Guid.Empty)
        {
            errors["membershipPlanId"] = ["Select a membership plan."];
        }

        if (request.StartDate == default)
        {
            errors["startDate"] = ["Start date is required."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The subscription details are invalid.", errors);
        }
    }

    public static void ValidateRenew(RenewSubscriptionRequest request)
    {
        if (request.MembershipPlanId == Guid.Empty)
        {
            throw new AppValidationException(
                "The renewal details are invalid.",
                new Dictionary<string, string[]> { ["membershipPlanId"] = ["Select a membership plan."] });
        }
    }
}
