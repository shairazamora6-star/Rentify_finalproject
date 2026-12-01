namespace Rentify.Api.Data.Entities;

public sealed class LegacyUserAddress
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string City { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
