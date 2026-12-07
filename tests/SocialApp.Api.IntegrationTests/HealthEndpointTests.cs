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
}
