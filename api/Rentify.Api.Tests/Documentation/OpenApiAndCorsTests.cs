using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Rentify.Api.Tests.Documentation;

public sealed class OpenApiAndCorsTests
{
    [Fact]
    public async Task SwaggerDocumentListsTheRegistrationRouteAndAntiforgeryHeader()
    {
        await using var factory = new ApiFactory()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");
        var document = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/auth/register", document, StringComparison.Ordinal);
        Assert.Contains("X-CSRF-TOKEN", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CorsAllowsTheFrontendOriginAndCredentials()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/register");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-token");

        using var response = await client.SendAsync(request);

        Assert.Equal("http://localhost:5173", response.Headers
            .GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true", response.Headers
            .GetValues("Access-Control-Allow-Credentials").Single());
    }
}
