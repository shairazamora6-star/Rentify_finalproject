using Microsoft.EntityFrameworkCore;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;
using Xunit;

namespace Rentify.Api.Tests.Data;

public sealed class LegacyMappingTests
{
    [Fact]
    public void LegacyEntities_MapToVerifiedTablesAndKeys()
    {
        var options = new DbContextOptionsBuilder<RentifyDbContext>()
            .UseSqlServer(
                "Server=(local);Database=RentifyDB;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "rentify_api"))
            .Options;
        using var context = new RentifyDbContext(options);

        var listing = context.Model.FindEntityType(typeof(LegacyListing))!;
        var user = context.Model.FindEntityType(typeof(LegacyUser))!;
        var credential = context.Model.FindEntityType(typeof(CustomerCredential))!;
        var booking = context.Model.FindEntityType(typeof(RentalBooking))!;

        Assert.Equal("items", listing.GetTableName());
        Assert.Equal("dbo", listing.GetSchema());
        Assert.Equal(typeof(int), listing.FindPrimaryKey()!.Properties.Single().ClrType);
        Assert.Equal("users", user.GetTableName());
        Assert.Equal("dbo", user.GetSchema());
        Assert.Equal(typeof(int), user.FindPrimaryKey()!.Properties.Single().ClrType);
        Assert.Equal("rentify_api", credential.GetSchema());
        Assert.Equal("rentify_api", booking.GetSchema());
        Assert.Equal(typeof(DateOnly), booking.FindProperty(nameof(RentalBooking.StartDate))!.ClrType);
        Assert.Equal(typeof(DateOnly), booking.FindProperty(nameof(RentalBooking.EndDate))!.ClrType);
    }
}
