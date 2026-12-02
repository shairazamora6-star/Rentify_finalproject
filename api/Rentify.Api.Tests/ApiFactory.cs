using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rentify.Api.Data;

namespace Rentify.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<global::Program>
{
    private readonly string databaseName = $"RentifyTests-{Guid.NewGuid():N}";
    private readonly string attachmentDirectory =
        Path.Combine(AppContext.BaseDirectory, "test-attachments", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Rentify"] =
                    "Server=(local);Database=RentifyDB;Trusted_Connection=True;TrustServerCertificate=True",
                ["Messaging:CanonicalOwnerId"] = "12",
                ["OwnerBootstrap:Codes:12"] = "test-owner-bootstrap-random-code-32",
                ["Messaging:AttachmentDirectory"] = attachmentDirectory
            }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<RentifyDbContext>>();
            services.RemoveAll<DbContextOptions<RentifyDbContext>>();
            services.AddDbContext<RentifyDbContext>(options =>
                options.UseInMemoryDatabase(databaseName));
        });
    }

    public async Task SeedAsync(Action<RentifyDbContext> seed)
    {
        using var scope = Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
        await context.Database.EnsureCreatedAsync();
        seed(context);
        await context.SaveChangesAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(attachmentDirectory))
        {
            Directory.Delete(attachmentDirectory, recursive: true);
        }
    }
}
