using System.Net;
using System.Net.Http.Json;
using SocialApp.Application.Auth;
using SocialApp.Application.Profiles;

namespace SocialApp.Api.IntegrationTests;

public class AuthFlowTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private readonly HttpClient _client;

    public AuthFlowTests(IsolatedWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task RegisterLoginProfileFlow_Works()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"user{suffix}@example.com";
        var handle = $"user{suffix}";

        using var registerResponse = await SendJsonAsync(HttpMethod.Post, "/api/auth/register", new
        {
            email,
            password = "Password123",
            handle,
            displayName = "測試使用者"
        });

        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var registeredUser = await registerResponse.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.NotNull(registeredUser);
        Assert.Equal(handle, registeredUser.Handle);

        using var meResponse = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        using var profileResponse = await _client.GetAsync($"/api/profiles/{handle}");
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);

        using var updateResponse = await SendJsonAsync(HttpMethod.Put, "/api/profiles/me", new
        {
            handle,
            displayName = "更新後的名字",
            bio = "這是繁體中文 bio",
            avatarUrl = (string?)null
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updatedProfile = await updateResponse.Content.ReadFromJsonAsync<ProfileResponse>();
        Assert.NotNull(updatedProfile);
        Assert.Equal("更新後的名字", updatedProfile.DisplayName);
        Assert.Equal("這是繁體中文 bio", updatedProfile.Bio);

        using var logoutResponse = await SendAsync(HttpMethod.Post, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        using var loggedOutMeResponse = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, loggedOutMeResponse.StatusCode);

        using var loginResponse = await SendJsonAsync(HttpMethod.Post, "/api/auth/login", new
        {
            email,
            password = "Password123",
            rememberMe = true
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
    }

    [Fact]
    public async Task MutatingRequestWithoutCsrfHeader_ReturnsForbidden()
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "csrf@example.com",
            password = "Password123",
            handle = "csrfuser",
            displayName = "CSRF User"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<HttpResponseMessage> SendJsonAsync<T>(HttpMethod method, string url, T payload)
    {
        using var request = new HttpRequestMessage(method, url)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await _client.SendAsync(request);
    }
}
