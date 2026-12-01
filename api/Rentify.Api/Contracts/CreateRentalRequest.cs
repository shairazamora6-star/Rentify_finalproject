namespace Rentify.Api.Contracts;

public sealed record CreateRentalRequest(
    string? PaymentMethod,
    IReadOnlyList<CreateRentalItemRequest>? Items);

public sealed record CreateRentalItemRequest(
    int ItemId,
    DateOnly StartDate,
    DateOnly EndDate);
