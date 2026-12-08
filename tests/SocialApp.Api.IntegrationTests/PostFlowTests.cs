using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SocialApp.Application.Posts;
using SocialApp.Application.Social;
using SocialApp.Domain.Enums;

namespace SocialApp.Api.IntegrationTests;

public class PostFlowTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly IsolatedWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public PostFlowTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ArticleCreatePublishReadUpdateArchiveFlow_Works()
    {
        var handle = await RegisterUserAsync();

        var createResponse = await SendJsonAsync(HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Article,
            title = "我的第一篇文章",
            summary = "文章摘要",
            bodyMarkdown = "# 你好\n\n這是內容",
            coverImageUrl = (string?)null,
            embedUrl = (string?)null,
            tags = new[] { "測試", "dotnet" },
            status = PostStatus.Draft
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(PostStatus.Draft, created.Status);
        Assert.Equal(2, created.Tags.Count);

        using var anonymousClient = _factory.CreateClient();
        using var draftDetailResponse = await anonymousClient.GetAsync($"/api/posts/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, draftDetailResponse.StatusCode);

        var publishResponse = await SendJsonAsync(HttpMethod.Put, $"/api/posts/{created.Id}", new
        {
            kind = PostKind.Article,
            title = "我的第一篇文章",
            summary = "更新後摘要",
            bodyMarkdown = "# 你好\n\n更新後內容",
            coverImageUrl = (string?)null,
            embedUrl = (string?)null,
            tags = new[] { "測試", "aspnet" },
            status = PostStatus.Published
        });

        Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);
        var published = await publishResponse.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        Assert.NotNull(published);
        Assert.Equal(PostStatus.Published, published.Status);
        Assert.NotNull(published.PublishedAt);
        Assert.Equal(created.Slug, published.Slug);
        Assert.Contains(published.Tags, tag => tag.Name == "aspnet" && tag.Slug == "aspnet");

        using var detailResponse = await anonymousClient.GetAsync($"/api/posts/by-handle/{handle}/{published.Slug}");
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);

        using var listResponse = await anonymousClient.GetAsync("/api/posts?kind=Article&tag=aspnet");
        var listErrorBody = await listResponse.Content.ReadAsStringAsync();
        Assert.True(listResponse.StatusCode == HttpStatusCode.OK, $"Expected OK but got {(int)listResponse.StatusCode}: {listErrorBody}");
        var feed = await listResponse.Content.ReadFromJsonAsync<FeedResponse>(JsonOptions);
        Assert.NotNull(feed);
        Assert.Contains(feed.Items, item => item.Id == published.Id);

        using var tagsResponse = await anonymousClient.GetAsync("/api/tags");
        Assert.Equal(HttpStatusCode.OK, tagsResponse.StatusCode);
        var tagsBody = await tagsResponse.Content.ReadAsStringAsync();
        var tagSummaries = JsonSerializer.Deserialize<List<TagSummaryResponse>>(tagsBody, JsonOptions);
        Assert.NotNull(tagSummaries);
        var aspnetTag = Assert.Single(tagSummaries, tag => tag.Slug == "aspnet");
        Assert.Equal("aspnet", aspnetTag.Name);
        Assert.True(aspnetTag.PostCount == 1, $"Expected aspnet count 1 but got {aspnetTag.PostCount}. Tags JSON: {tagsBody}");
        Assert.DoesNotContain(tagSummaries, tag => tag.Slug == "dotnet");

        using var archiveResponse = await SendAsync(HttpMethod.Delete, $"/api/posts/{published.Id}");
        Assert.Equal(HttpStatusCode.NoContent, archiveResponse.StatusCode);

        using var archivedDetailResponse = await anonymousClient.GetAsync($"/api/posts/by-handle/{handle}/{published.Slug}");
        Assert.Equal(HttpStatusCode.NotFound, archivedDetailResponse.StatusCode);
    }

    [Fact]
    public async Task VlogCreate_StoresCanonicalEmbed_AndRejectsUnsupportedUrl()
    {
        await RegisterUserAsync();

        var invalidResponse = await SendJsonAsync(HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Vlog,
            title = "無效影片",
            bodyMarkdown = "說明",
            embedUrl = "https://example.com/video/1",
            tags = Array.Empty<string>(),
            status = PostStatus.Draft
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        var createResponse = await SendJsonAsync(HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Vlog,
            title = "影片標題",
            bodyMarkdown = "影片說明",
            embedUrl = "https://youtu.be/dQw4w9WgXcQ",
            tags = new[] { "vlog" },
            status = PostStatus.Published
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var vlog = await createResponse.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        Assert.NotNull(vlog);
        Assert.Equal("YouTube", vlog.EmbedProvider);
        Assert.Equal("dQw4w9WgXcQ", vlog.EmbedId);
        Assert.Equal("https://www.youtube.com/embed/dQw4w9WgXcQ", vlog.EmbedUrl);
    }

    [Fact]
    public async Task CreatePostWithoutAuthentication_ReturnsUnauthorized()
    {
        using var response = await SendJsonAsync(HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Article,
            title = "未登入文章",
            bodyMarkdown = "內容",
            tags = Array.Empty<string>(),
            status = PostStatus.Draft
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private async Task<string> RegisterUserAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var handle = $"postuser{suffix}";
        using var response = await SendJsonAsync(HttpMethod.Post, "/api/auth/register", new
        {
            email = $"{handle}@example.com",
            password = "Password123",
            handle,
            displayName = "文章測試使用者"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return handle;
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
