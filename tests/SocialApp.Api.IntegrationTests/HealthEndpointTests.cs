using System.Net;

namespace SocialApp.Api.IntegrationTests;

public class HealthEndpointTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(IsolatedWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsSuccess()
    {
        using var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HealthDb_WithoutKey_ReturnsNotFound()
    {
        using var response = await _client.GetAsync("/health/db");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task HealthDb_WithWrongKey_ReturnsNotFound()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/db");
        request.Headers.Add("X-Health-Key", "wrong-key");
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task HealthDb_WithConfiguredKey_ReturnsOk()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/db");
        request.Headers.Add("X-Health-Key", "integration-health-key");
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("ok", body);
    }
}
