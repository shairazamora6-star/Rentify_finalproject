namespace Rentify.Api.Data.Entities;

public sealed class LegacyLocation
{
    public int Id { get; set; }
    public string City { get; set; } = string.Empty;
    public string? State { get; set; }
}
