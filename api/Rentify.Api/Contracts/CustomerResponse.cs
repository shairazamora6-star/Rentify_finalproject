namespace Rentify.Api.Contracts;

public sealed record CustomerResponse(CustomerProfile User);

public sealed record CustomerProfile(
    int Id,
    string Name,
    string Email,
    string? Location,
    string? Avatar);
