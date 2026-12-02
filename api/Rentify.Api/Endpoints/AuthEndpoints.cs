using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Rentify.Api.Contracts;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth");
        group.MapGet("/csrf", GetCsrfToken);
        group.MapPost("/register", RegisterAsync).AllowAnonymous();
        group.MapPost("/login", LoginAsync).AllowAnonymous();
        group.MapPost("/owner/register", RegisterOwnerAsync).AllowAnonymous();
        group.MapPost("/owner/login", LoginOwnerAsync).AllowAnonymous();
        group.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();
        group.MapPost("/logout", LogoutAsync).RequireAuthorization();
        return endpoints;
    }

    private static IResult GetCsrfToken(HttpContext httpContext, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(httpContext);
        return Results.Ok(new { token = tokens.RequestToken });
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest? request,
        HttpContext httpContext,
        IAntiforgery antiforgery,
        RentifyDbContext db,
        IPasswordHasher<LegacyUser> passwordHasher,
        CancellationToken cancellationToken)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        var name = request?.Name?.Trim();
        var email = request?.Email?.Trim();
        var password = request?.Password;
        var validationErrors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
        {
            validationErrors["name"] = ["Name is required and must be 200 characters or fewer."];
        }
        if (!IsValidEmail(email))
        {
            validationErrors["email"] = ["A valid email address of 255 characters or fewer is required."];
        }
        if (password is null || password.Length < 8 || password.Length > 128)
        {
            validationErrors["password"] = ["Password must be between 8 and 128 characters."];
        }
        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        var normalizedEmail = NormalizeEmail(email!);
        var existingCredential = await db.CustomerCredentials
            .AnyAsync(credential => credential.NormalizedEmail == normalizedEmail, cancellationToken);
        var existingUser = await db.Users
            .AnyAsync(user => user.Email.ToUpper() == normalizedEmail, cancellationToken);
        if (existingCredential || existingUser)
        {
            return Results.Conflict(new { error = "An account with this email already exists." });
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var now = DateTime.UtcNow;
        var user = new LegacyUser
        {
            FullName = name!,
            Email = email!,
            PasswordHash = string.Empty,
            Status = "active",
            JoinedDate = DateOnly.FromDateTime(now),
            CreatedAt = now,
            UpdatedAt = now
        };
        var passwordHash = passwordHasher.HashPassword(user, password!);
        user.PasswordHash = passwordHash;

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            db.CustomerCredentials.Add(new CustomerCredential
            {
                UserId = user.Id,
                NormalizedEmail = normalizedEmail,
                PasswordHash = passwordHash,
                CreatedAt = now
            });
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            return Results.Conflict(new { error = "An account with this email already exists." });
        }

        return Results.Created("/api/auth/me", ToCustomerResponse(user, null));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest? request,
        HttpContext httpContext,
        IAntiforgery antiforgery,
        RentifyDbContext db,
        IPasswordHasher<LegacyUser> passwordHasher,
        CancellationToken cancellationToken)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        var email = request?.Email?.Trim();
        var password = request?.Password;
        if (string.IsNullOrWhiteSpace(email) || password is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["credentials"] = ["Email and password are required."]
            });
        }

        var normalizedEmail = NormalizeEmail(email);
        var credential = await db.CustomerCredentials
            .SingleOrDefaultAsync(
                item => item.NormalizedEmail == normalizedEmail,
                cancellationToken);
        var user = credential is null
            ? null
            : await db.Users.SingleOrDefaultAsync(item => item.Id == credential.UserId, cancellationToken);

        if (credential is null
            || user is null
            || !string.Equals(user.Status, "active", StringComparison.OrdinalIgnoreCase)
            || passwordHasher.VerifyHashedPassword(user, credential.PasswordHash, password)
                == PasswordVerificationResult.Failed)
        {
            return Results.Unauthorized();
        }

        if (passwordHasher.VerifyHashedPassword(user, credential.PasswordHash, password)
            == PasswordVerificationResult.SuccessRehashNeeded)
        {
            var updatedHash = passwordHasher.HashPassword(user, password);
            credential.PasswordHash = updatedHash;
            user.PasswordHash = updatedHash;
            await db.SaveChangesAsync(cancellationToken);
        }

        await SignInAsync(httpContext, user);
        return Results.Ok(ToCustomerResponse(user, null));
    }

    private static async Task<IResult> RegisterOwnerAsync(
        OwnerRegisterRequest? request,
        HttpContext httpContext,
        IAntiforgery antiforgery,
        IConfiguration configuration,
        RentifyDbContext db,
        IPasswordHasher<LegacyAdminUser> passwordHasher,
        CancellationToken cancellationToken)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        if (request is null || request.OwnerId <= 0 || !IsValidEmail(request.Email)
            || request.Password is not { Length: >= 8 and <= 128 }
            || request.BootstrapCode is not { Length: >= 32 and <= 256 })
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["credentials"] = ["A valid owner ID, registered owner email, password, and bootstrap code are required."]
            });
        }

        if (!int.TryParse(configuration["Messaging:CanonicalOwnerId"], out var canonicalOwnerId)
            || canonicalOwnerId <= 0)
        {
            return Results.Problem(
                title: "Canonical Owner is not configured.",
                detail: "Set Messaging:CanonicalOwnerId to the verified legacy Owner account ID before enabling Owner registration.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        if (request.OwnerId != canonicalOwnerId)
        {
            return Results.Conflict(new { error = "Only the configured canonical Owner account can be initialized." });
        }

        var expectedCode = configuration[$"OwnerBootstrap:Codes:{request.OwnerId}"];
        if (expectedCode is not { Length: >= 32 and <= 256 }
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedCode),
                Encoding.UTF8.GetBytes(request.BootstrapCode)))
        {
            return Results.Unauthorized();
        }

        var normalizedEmail = NormalizeEmail(request.Email!);
        var owners = await db.AdminUsers
            .Where(owner => owner.Id == request.OwnerId
                && owner.Email != null
                && owner.Email.ToUpper() == normalizedEmail)
            .ToListAsync(cancellationToken);
        var owner = owners.SingleOrDefault();
        if (owner is null)
        {
            return Results.Conflict(new { error = "The configured canonical Owner ID and email do not match a legacy Owner account." });
        }

        if (await db.OwnerCredentials.AnyAsync(
                credential => credential.OwnerId == owner.Id
                    || credential.NormalizedEmail == normalizedEmail,
                cancellationToken))
        {
            return Results.Conflict(new { error = "Owner credentials have already been initialized." });
        }

        var now = DateTime.UtcNow;
        db.OwnerCredentials.Add(new OwnerCredential
        {
            OwnerId = owner.Id,
            NormalizedEmail = normalizedEmail,
            PasswordHash = passwordHasher.HashPassword(owner, request.Password!),
            CreatedAt = now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { error = "Owner credentials have already been initialized." });
        }

        return Results.Created("/api/auth/owner/me", new
        {
            ownerId = owner.Id,
            owner.FullName,
            owner.Email,
            role = "Owner"
        });
    }

    private static async Task<IResult> LoginOwnerAsync(
        LoginRequest? request,
        HttpContext httpContext,
        IAntiforgery antiforgery,
        IConfiguration configuration,
        RentifyDbContext db,
        IPasswordHasher<LegacyAdminUser> passwordHasher,
        CancellationToken cancellationToken)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        var email = request?.Email?.Trim();
        var password = request?.Password;
        if (!IsValidEmail(email) || password is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["credentials"] = ["A valid email address and password are required."]
            });
        }

        var normalizedEmail = NormalizeEmail(email!);
        if (!int.TryParse(configuration["Messaging:CanonicalOwnerId"], out var canonicalOwnerId)
            || canonicalOwnerId <= 0)
        {
            return Results.Problem(
                title: "Canonical Owner is not configured.",
                detail: "Set Messaging:CanonicalOwnerId to the verified legacy Owner account ID.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        var credential = await db.OwnerCredentials
            .SingleOrDefaultAsync(
                item => item.OwnerId == canonicalOwnerId && item.NormalizedEmail == normalizedEmail,
                cancellationToken);
        var owner = credential is null
            ? null
            : await db.AdminUsers.SingleOrDefaultAsync(item => item.Id == credential.OwnerId, cancellationToken);
        if (credential is null
            || owner is null
            || !string.Equals(owner.Email, email, StringComparison.OrdinalIgnoreCase)
            || passwordHasher.VerifyHashedPassword(owner, credential.PasswordHash, password)
                == PasswordVerificationResult.Failed)
        {
            return Results.Unauthorized();
        }

        await SignInOwnerAsync(httpContext, owner);
        return Results.Ok(new
        {
            ownerId = owner.Id,
            owner.FullName,
            owner.Email,
            role = "Owner"
        });
    }

    private static async Task<IResult> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        IConfiguration configuration,
        RentifyDbContext db,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Results.Unauthorized();
        }

        if (string.Equals(principal.FindFirstValue(ClaimTypes.Role), "Owner", StringComparison.Ordinal))
        {
            if (!int.TryParse(configuration["Messaging:CanonicalOwnerId"], out var canonicalOwnerId)
                || canonicalOwnerId != userId
                || !await db.OwnerCredentials.AnyAsync(item => item.OwnerId == userId, cancellationToken))
            {
                return Results.Unauthorized();
            }
            var owner = await db.AdminUsers.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
            return owner is null
                ? Results.Unauthorized()
                : Results.Ok(new
                {
                    owner = new { owner.Id, owner.FullName, owner.Email, owner.AvatarUrl },
                    role = "Owner"
                });
        }

        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        var location = await db.UserAddresses.AsNoTracking()
            .Where(address => address.UserId == userId)
            .OrderByDescending(address => address.CreatedAt)
            .Select(address => address.City)
            .FirstOrDefaultAsync(cancellationToken);

        return Results.Ok(ToCustomerResponse(user, location));
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext httpContext,
        IAntiforgery antiforgery)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.Ok(new { message = "Signed out." });
    }

    private static async Task<IResult?> ValidateAntiforgeryAsync(
        HttpContext httpContext,
        IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(httpContext);
            return null;
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest(new { error = "A valid antiforgery token is required." });
        }
    }

    private static async Task SignInAsync(HttpContext httpContext, LegacyUser user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, "User")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme));

        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }

    private static async Task SignInOwnerAsync(HttpContext httpContext, LegacyAdminUser owner)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, owner.Id.ToString()),
            new Claim(ClaimTypes.Name, owner.FullName),
            new Claim(ClaimTypes.Email, owner.Email ?? ""),
            new Claim(ClaimTypes.Role, "Owner")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme));

        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }

    private static CustomerResponse ToCustomerResponse(LegacyUser user, string? location) =>
        new(new CustomerProfile(user.Id, user.FullName, user.Email, location, user.AvatarUrl));

    private static bool IsValidEmail(string? email) =>
        email is { Length: <= 255 }
        && MailAddress.TryCreate(email, out var address)
        && string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException { Number: 2601 or 2627 };

    private sealed record RegisterRequest(string? Name, string? Email, string? Password);

    private sealed record LoginRequest(string? Email, string? Password);

    private sealed record OwnerRegisterRequest(
        int OwnerId,
        string? Email,
        string? Password,
        string? BootstrapCode);
}
