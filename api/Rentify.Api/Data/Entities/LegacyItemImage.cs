namespace Rentify.Api.Data.Entities;

public sealed class LegacyItemImage
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
}
