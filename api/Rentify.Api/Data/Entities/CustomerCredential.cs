namespace Rentify.Api.Data.Entities;

public sealed class CustomerCredential
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
