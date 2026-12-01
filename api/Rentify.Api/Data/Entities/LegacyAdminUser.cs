namespace Rentify.Api.Data.Entities;

public sealed class LegacyAdminUser
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
}
