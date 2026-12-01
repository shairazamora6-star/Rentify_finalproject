using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Rentify.Api.Data;
using System.Text.RegularExpressions;
using Xunit;

namespace Rentify.Api.Tests.Data;

public sealed class MigrationSafetyTests
{
    [Fact]
    public void GeneratedMigration_ChangesOnlyRentifyApiSchema()
    {
        var options = new DbContextOptionsBuilder<RentifyDbContext>()
            .UseSqlServer(
                "Server=(local);Database=RentifyDB;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "rentify_api"))
            .Options;
        using var context = new RentifyDbContext(options);

        var script = context.GetService<IMigrator>().GenerateScript();

        Assert.Contains("CREATE SCHEMA [rentify_api]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CREATE TABLE [rentify_api].[CustomerCredentials]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CREATE TABLE [rentify_api].[RentalBookings]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[rentify_api].[__EFMigrationsHistory]", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(
            new Regex(@"(?im)^\s*(?:CREATE|ALTER|DROP)\s+TABLE\s+\[(?!rentify_api\])"),
            script);
    }
}
