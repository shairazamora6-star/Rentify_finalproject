using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;
using Rentify.Api.Endpoints;
using Rentify.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<RentifyDbContext>((services, options) =>
{
    var connectionString = services.GetRequiredService<IConfiguration>()
        .GetConnectionString("Rentify")
        ?? throw new InvalidOperationException("ConnectionStrings:Rentify is required.");
    options.UseSqlServer(connectionString, sql =>
        sql.MigrationsHistoryTable("__EFMigrationsHistory", "rentify_api"));
});
builder.Services.AddScoped<IPasswordHasher<LegacyUser>, PasswordHasher<LegacyUser>>();
builder.Services.AddScoped<IPasswordHasher<LegacyAdminUser>, PasswordHasher<LegacyAdminUser>>();
builder.Services.AddScoped<RentalService>();
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddSingleton<IMessageAttachmentStore, LocalMessageAttachmentStore>();
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 6 * 1024 * 1024;
});
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "Rentify.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Rentify.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.UseAuthentication();
app.UseAuthorization();
app.MapCatalogEndpoints();
app.MapAuthEndpoints();
app.MapRentalEndpoints();
app.MapMessageEndpoints();

app.Run();

public partial class Program { }
