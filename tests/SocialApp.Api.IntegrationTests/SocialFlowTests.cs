using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialApp.Application.Posts;
using SocialApp.Application.Social;
using SocialApp.Domain.Enums;
using SocialApp.Infrastructure.Persistence;

namespace SocialApp.Api.IntegrationTests;

public class SocialFlowTests : IClassFixture<IsolatedWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly IsolatedWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public SocialFlowTests(IsolatedWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CommentsLikesFollowsAndFollowingFeed_Work()
    {
        var authorHandle = await RegisterAsync(_client, "author");
        var post = await CreatePostAsync(_client);
        using var readerClient = _factory.CreateClient();
        var readerHandle = await RegisterAsync(readerClient, "reader");

        using var followResponse = await SendJsonAsync(readerClient, HttpMethod.Post, $"/api/users/{authorHandle}/follow", new { });
        Assert.Equal(HttpStatusCode.OK, followResponse.StatusCode);
        var followState = await followResponse.Content.ReadFromJsonAsync<FollowStateResponse>(JsonOptions);
        Assert.NotNull(followState);
        Assert.True(followState.IsFollowing);
        Assert.Equal(1, followState.FollowerCount);

        using var likeResponse = await SendJsonAsync(readerClient, HttpMethod.Post, $"/api/posts/{post.Id}/like", new { });
        Assert.Equal(HttpStatusCode.OK, likeResponse.StatusCode);
        using var likeAgainResponse = await SendJsonAsync(readerClient, HttpMethod.Post, $"/api/posts/{post.Id}/like", new { });
        Assert.Equal(HttpStatusCode.OK, likeAgainResponse.StatusCode);

        using var commentResponse = await SendJsonAsync(readerClient, HttpMethod.Post, $"/api/posts/{post.Id}/comments", new
        {
            body = "第一則留言",
            parentCommentId = (Guid?)null
        });
        Assert.Equal(HttpStatusCode.Created, commentResponse.StatusCode);
        var comment = await commentResponse.Content.ReadFromJsonAsync<CommentResponse>(JsonOptions);
        Assert.NotNull(comment);

        using var replyResponse = await SendJsonAsync(_client, HttpMethod.Post, $"/api/posts/{post.Id}/comments", new
        {
            body = "作者回覆",
            parentCommentId = comment.Id
        });
        Assert.Equal(HttpStatusCode.Created, replyResponse.StatusCode);

        using var commentsResponse = await readerClient.GetAsync($"/api/posts/{post.Id}/comments");
        Assert.Equal(HttpStatusCode.OK, commentsResponse.StatusCode);
        var comments = await commentsResponse.Content.ReadFromJsonAsync<List<CommentResponse>>(JsonOptions);
        Assert.NotNull(comments);
        Assert.Single(comments);
        Assert.Single(comments[0].Replies);

        using var feedResponse = await readerClient.GetAsync("/api/feed/following");
        Assert.Equal(HttpStatusCode.OK, feedResponse.StatusCode);
        var feed = await feedResponse.Content.ReadFromJsonAsync<FeedResponse>(JsonOptions);
        Assert.NotNull(feed);
        Assert.Contains(feed.Items, item => item.Id == post.Id && item.LikeCount == 1 && item.CommentCount == 2);

        using var unlikeResponse = await SendAsync(readerClient, HttpMethod.Delete, $"/api/posts/{post.Id}/like");
        Assert.Equal(HttpStatusCode.OK, unlikeResponse.StatusCode);
        using var unfollowResponse = await SendAsync(readerClient, HttpMethod.Delete, $"/api/users/{authorHandle}/follow");
        Assert.Equal(HttpStatusCode.OK, unfollowResponse.StatusCode);

        using var emptyFeedResponse = await readerClient.GetAsync("/api/feed/following");
        var emptyFeed = await emptyFeedResponse.Content.ReadFromJsonAsync<FeedResponse>(JsonOptions);
        Assert.NotNull(emptyFeed);
        Assert.DoesNotContain(emptyFeed.Items, item => item.Id == post.Id);
    }

    [Fact]
    public async Task FeedCursorPagination_DoesNotSkipPostsWithSamePublishedAt()
    {
        var authorHandle = await RegisterAsync(_client, "cursorauthor");
        var first = await CreatePostAsync(_client);
        var second = await CreatePostAsync(_client);
        var third = await CreatePostAsync(_client);
        var expectedIds = new[] { first.Id, second.Id, third.Id };

        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var posts = await dbContext.Posts.Where(post => expectedIds.Contains(post.Id)).ToListAsync();
            Assert.Equal(3, posts.Count);
            var samePublishedAt = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
            foreach (var post in posts)
            {
                post.PublishedAt = samePublishedAt;
            }
            await dbContext.SaveChangesAsync();
        }

        using var readerClient = _factory.CreateClient();
        await RegisterAsync(readerClient, "cursorreader");
        using var followResponse = await SendJsonAsync(readerClient, HttpMethod.Post, $"/api/users/{authorHandle}/follow", new { });
        Assert.Equal(HttpStatusCode.OK, followResponse.StatusCode);

        var seenIds = new List<Guid>();
        string? cursor = null;
        for (var page = 0; page < 5; page++)
        {
            var url = "/api/feed/following?take=1" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            using var response = await readerClient.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var feed = await response.Content.ReadFromJsonAsync<FeedResponse>(JsonOptions);
            Assert.NotNull(feed);
            Assert.Single(feed.Items);
            Assert.DoesNotContain(feed.Items[0].Id, seenIds);
            seenIds.Add(feed.Items[0].Id);
            cursor = feed.NextCursor;
            if (cursor is null) break;
        }

        Assert.Equal(3, seenIds.Count);
        Assert.Equal(expectedIds.OrderBy(id => id), seenIds.OrderBy(id => id));

        using var invalidCursorResponse = await readerClient.GetAsync("/api/feed/following?cursor=not-a-cursor");
        Assert.Equal(HttpStatusCode.BadRequest, invalidCursorResponse.StatusCode);
    }

    [Fact]
    public async Task NestedReplyBeyondOneLevel_ReturnsBadRequest()
    {
        await RegisterAsync(_client, "nestedauthor");
        var post = await CreatePostAsync(_client);
        using var rootResponse = await SendJsonAsync(_client, HttpMethod.Post, $"/api/posts/{post.Id}/comments", new { body = "root", parentCommentId = (Guid?)null });
        var root = await rootResponse.Content.ReadFromJsonAsync<CommentResponse>(JsonOptions);
        using var replyResponse = await SendJsonAsync(_client, HttpMethod.Post, $"/api/posts/{post.Id}/comments", new { body = "reply", parentCommentId = root!.Id });
        var reply = await replyResponse.Content.ReadFromJsonAsync<CommentResponse>(JsonOptions);

        using var nestedResponse = await SendJsonAsync(_client, HttpMethod.Post, $"/api/posts/{post.Id}/comments", new { body = "too deep", parentCommentId = reply!.Id });
        Assert.Equal(HttpStatusCode.BadRequest, nestedResponse.StatusCode);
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

    private async Task<PostDetailResponse> CreatePostAsync(HttpClient client)
    {
        using var response = await SendJsonAsync(client, HttpMethod.Post, "/api/posts", new
        {
            kind = PostKind.Article,
            title = $"社群測試文章 {Guid.NewGuid():N}",
            summary = "摘要",
            bodyMarkdown = "內容",
            tags = new[] { "social" },
            status = PostStatus.Published
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var post = await response.Content.ReadFromJsonAsync<PostDetailResponse>(JsonOptions);
        Assert.NotNull(post);
        return post;
    }

    private static async Task<HttpResponseMessage> SendJsonAsync<T>(HttpClient client, HttpMethod method, string url, T payload)
    {
        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(payload) };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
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
