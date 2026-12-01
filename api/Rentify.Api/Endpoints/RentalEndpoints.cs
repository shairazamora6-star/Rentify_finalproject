using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Rentify.Api.Contracts;
using Rentify.Api.Services;

namespace Rentify.Api.Endpoints;

public static class RentalEndpoints
{
    public static IEndpointRouteBuilder MapRentalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/rentals").RequireAuthorization();
        group.MapPost("/", CreateAsync);
        group.MapGet("/", GetForCustomerAsync);
        return endpoints;
    }

    private static async Task<IResult> CreateAsync(
        CreateRentalRequest? request,
        HttpContext httpContext,
        IAntiforgery antiforgery,
        RentalService rentalService,
        CancellationToken cancellationToken)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(httpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest(new { error = "A valid antiforgery token is required." });
        }

        if (request is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["request"] = ["A reservation request is required."]
            });
        }

        try
        {
            var rentals = await rentalService.CreateAsync(
                httpContext.User,
                request,
                cancellationToken);
            return Results.Created("/api/rentals", new RentalCollectionResponse(rentals));
        }
        catch (RentalAuthenticationException)
        {
            return Results.Unauthorized();
        }
        catch (RentalValidationException exception)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [exception.Field] = [exception.Message]
            });
        }
        catch (RentalConflictException exception)
        {
            return Results.Conflict(new { error = exception.Message });
        }
    }

    private static async Task<IResult> GetForCustomerAsync(
        HttpContext httpContext,
        RentalService rentalService,
        CancellationToken cancellationToken)
    {
        try
        {
            var rentals = await rentalService.GetForCustomerAsync(httpContext.User, cancellationToken);
            return Results.Ok(new RentalCollectionResponse(rentals));
        }
        catch (RentalAuthenticationException)
        {
            return Results.Unauthorized();
        }
    }
}
