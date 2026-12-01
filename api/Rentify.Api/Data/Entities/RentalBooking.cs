namespace Rentify.Api.Data.Entities;

public sealed class RentalBooking
{
    public int Id { get; set; }
    public int RenterId { get; set; }
    public int ListingId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal DamageInsurance { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
}
