namespace Rentify.Api.Data.Entities;

public sealed class LegacyItemReview
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string? ReviewerName { get; set; }
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}
