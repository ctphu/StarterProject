using System.Net;
using DevOpsLab.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace DevOpsLab.IntegrationTests.Api;

public class ChaosTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ChaosTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task ChaosOn_FailsApiRequests_ButNotHealthEndpoints()
    {
        var client = _factory
            .WithWebHostBuilder(builder => builder.UseSetting("Chaos:ErrorPercent", "100"))
            .CreateClient();

        var api = await client.GetAsync("/api/products");
        var health = await client.GetAsync("/healthz/live");

        Assert.Equal(HttpStatusCode.InternalServerError, api.StatusCode);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task ChaosOn_BeforeStartDelay_DoesNotFailRequests()
    {
        var client = _factory
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Chaos:ErrorPercent", "100");
                builder.UseSetting("Chaos:StartAfterSeconds", "3600");
            })
            .CreateClient();

        var api = await client.GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.OK, api.StatusCode);
    }
}