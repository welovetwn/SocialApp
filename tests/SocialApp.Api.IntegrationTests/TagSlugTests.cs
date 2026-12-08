using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialApp.Application.Posts;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.IntegrationTests;

public class TagSlugTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly IsolatedWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public TagSlugTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PostWithCollidingTagSlugs_UsesSingleTag()
    {
        await RegisterAsync(_client, "slugdedupe");

        using var response = await SendJsonAsync(_client, HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Article,
            title = $"slug dedupe {Guid.NewGuid():N}",
            summary = "摘要",
            bodyMarkdown = "內容",
            tags = new[] { "Hello World", "hello-world", "HELLO  WORLD" },
            status = PostStatus.Published
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var post = await response.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        Assert.NotNull(post);
        Assert.Single(post.Tags);
        Assert.Equal("hello-world", post.Tags[0].Slug);

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await dbContext.Tags.CountAsync(tag => tag.Slug == "hello-world"));
    }

    [Fact]
    public async Task ConcurrentPostsWithSameNewTag_CreateSingleTag()
    {
        var tagName = $"racetag{Guid.NewGuid():N}"[..20];
        using var firstClient = _factory.CreateClient();
        using var secondClient = _factory.CreateClient();
        await RegisterAsync(firstClient, "racea");
        await RegisterAsync(secondClient, "raceb");

        var firstTask = SendJsonAsync(firstClient, HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Article,
            title = $"race a {Guid.NewGuid():N}",
            summary = "摘要",
            bodyMarkdown = "內容",
            tags = new[] { tagName },
            status = PostStatus.Published
        });
        var secondTask = SendJsonAsync(secondClient, HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Article,
            title = $"race b {Guid.NewGuid():N}",
            summary = "摘要",
            bodyMarkdown = "內容",
            tags = new[] { tagName },
            status = PostStatus.Published
        });

        using var firstResponse = await firstTask;
        using var secondResponse = await secondTask;
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var firstPost = await firstResponse.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        var secondPost = await secondResponse.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        Assert.NotNull(firstPost);
        Assert.NotNull(secondPost);
        var firstBody = await firstResponse.Content.ReadAsStringAsync();
        var secondBody = await secondResponse.Content.ReadAsStringAsync();
        Assert.True(firstPost.Tags.Count > 0, $"firstPost tags empty. Body: {firstBody}");
        Assert.True(secondPost.Tags.Count > 0, $"secondPost tags empty. Body: {secondBody}");
        Assert.Equal(firstPost.Tags[0].Slug, secondPost.Tags[0].Slug);

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tags = await dbContext.Tags
            .Include(tag => tag.PostTags)
            .Where(tag => tag.Slug == firstPost.Tags[0].Slug)
            .ToListAsync();
        Assert.Single(tags);
        Assert.Equal(2, tags[0].PostTags.Count);
    }

    private async Task<string> RegisterAsync(HttpClient client, string prefix)
    {
        var handle = $"{prefix}{Guid.NewGuid():N}"[..20];
        using var response = await SendJsonAsync(client, HttpMethod.Post, "/api/auth/register", new
        {
            email = $"{handle}@example.com",
            password = "Password123",
            handle,
            displayName = handle
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return handle;
    }

    private static async Task<HttpResponseMessage> SendJsonAsync<T>(HttpClient client, HttpMethod method, string url, T payload)
    {
        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(payload) };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await client.SendAsync(request);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
