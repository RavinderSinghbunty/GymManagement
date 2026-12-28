using GymManagement.Application.Payments;

namespace GymManagement.API.OpenApi;

// Schemas for the two endpoints that return anonymous objects. Used only as OpenAPI metadata.

public sealed record ApiStatusDocument(string Name, string Version, string Timezone);

public sealed record SubscriptionPaymentsDocument(
    SubscriptionFeeSummaryResponse Summary,
    IReadOnlyList<PaymentResponse> Payments);
