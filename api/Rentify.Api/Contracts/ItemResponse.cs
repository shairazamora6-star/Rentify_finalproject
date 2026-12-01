namespace Rentify.Api.Contracts;

public sealed record ItemResponse(
    int Id,
    string Title,
    string? Description,
    decimal Price,
    string PricePeriod,
    string? Category,
    string? Image,
    IReadOnlyList<string> Images,
    decimal? Rating,
    int Reviews,
    IReadOnlyList<ItemReviewResponse> ReviewList,
    string? Owner,
    string? OwnerAvatar,
    int OwnerId,
    string? Location,
    bool Featured,
    bool Available,
    IReadOnlyList<string> Features);

public sealed record ItemReviewResponse(
    string? Author,
    DateTime Date,
    byte Rating,
    string? Text);
