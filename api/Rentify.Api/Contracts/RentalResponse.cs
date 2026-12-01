namespace Rentify.Api.Contracts;

public sealed record RentalCollectionResponse(IReadOnlyList<RentalResponse> Rentals);

public sealed record RentalResponse(
    int Id,
    int ItemId,
    string ItemTitle,
    string? Image,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    string PaymentMethod,
    decimal Subtotal,
    decimal ServiceFee,
    decimal DamageInsurance,
    decimal Total);
