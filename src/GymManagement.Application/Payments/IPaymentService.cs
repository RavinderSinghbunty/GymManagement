using GymManagement.Application.Common;

namespace GymManagement.Application.Payments;

public interface IPaymentService
{
    Task<PagedResult<PaymentResponse>> ListAsync(PaymentListQuery query, CancellationToken cancellationToken);
    Task<PaymentResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<PaymentResponse> RecordAsync(Guid subscriptionId, RecordPaymentRequest request, CancellationToken cancellationToken);
    Task<MemberFeeSummaryResponse> GetMemberSummaryAsync(Guid memberId, CancellationToken cancellationToken);
    Task<SubscriptionFeeSummaryResponse> GetSubscriptionSummaryAsync(Guid subscriptionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentResponse>> ListForSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken);
    Task<PaymentRefundResponse> RecordRefundAsync(Guid paymentId, RecordRefundRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentRefundResponse>> ListRefundsAsync(Guid paymentId, CancellationToken cancellationToken);
    Task<PaymentResponse> ReverseAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken);
    Task<PaymentReceiptResponse> GetReceiptAsync(Guid paymentId, CancellationToken cancellationToken);
    Task<FinancialSummaryResponse> GetFinancialSummaryAsync(CancellationToken cancellationToken);
    Task<CollectionReportResponse> GetCollectionReportAsync(CollectionReportQuery query, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutstandingBalanceResponse>> GetOutstandingBalancesAsync(CancellationToken cancellationToken);
}
