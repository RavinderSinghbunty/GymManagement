using GymManagement.Application.Common;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.Payments;

public static class PaymentValidator
{
    public static void ValidateRecord(RecordPaymentRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount)
        {
            errors["amount"] = ["Payment amount must be greater than zero and use at most 2 decimal places."];
        }

        if (!Enum.IsDefined(request.Method) || request.Method == 0)
        {
            errors["method"] = ["Payment method must be Cash, UPI or Bank Transfer."];
        }

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Trim().Length > 80)
        {
            errors["idempotencyKey"] = ["A unique submission key is required."];
        }

        if (!string.IsNullOrWhiteSpace(request.TransactionReference) && request.TransactionReference.Trim().Length > 80)
        {
            errors["transactionReference"] = ["Transaction reference cannot exceed 80 characters."];
        }

        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > 400)
        {
            errors["notes"] = ["Notes cannot exceed 400 characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The payment details are invalid.", errors);
        }
    }

    public static void ValidateRefund(RecordRefundRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Amount <= 0 || decimal.Round(request.Amount, 2) != request.Amount)
        {
            errors["amount"] = ["Refund amount must be greater than zero and use at most 2 decimal places."];
        }

        if (!Enum.IsDefined(request.Method) || request.Method == 0)
        {
            errors["method"] = ["Refund method must be Cash, UPI or Bank Transfer."];
        }

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 400)
        {
            errors["reason"] = ["Refund reason must be between 3 and 400 characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The refund details are invalid.", errors);
        }
    }

    public static void ValidateReversal(ReversePaymentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 400)
        {
            throw new AppValidationException(
                "The reversal details are invalid.",
                new Dictionary<string, string[]> { ["reason"] = ["Reversal reason must be between 3 and 400 characters."] });
        }
    }

    public static void ValidateList(PaymentListQuery query)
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

        if (query.Method.HasValue && !Enum.IsDefined(query.Method.Value))
        {
            errors["method"] = ["Payment method is invalid."];
        }

        if (query.From.HasValue && query.To.HasValue && query.From > query.To)
        {
            errors["from"] = ["From date cannot be after to date."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The payment list query is invalid.", errors);
        }
    }
}
