using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SocialApp.Domain.Entities;

namespace SocialApp.Infrastructure.Persistence;

public class ApplicationDbContext(DbContextOptions options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<PostTag> PostTags => Set<PostTag>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<PostLike> PostLikes => Set<PostLike>();
    public DbSet<Follow> Follows => Set<Follow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Profile>(entity =>
        {
            entity.HasKey(profile => profile.UserId);
            entity.Property(profile => profile.Handle).HasMaxLength(32).IsRequired();
            entity.Property(profile => profile.DisplayName).HasMaxLength(80).IsRequired();
            entity.Property(profile => profile.Bio).HasMaxLength(500);
            entity.Property(profile => profile.AvatarUrl).HasMaxLength(1000);
            entity.HasIndex(profile => profile.Handle).IsUnique();
            entity.HasOne<ApplicationUser>()
                .WithOne()
                .HasForeignKey<Profile>(profile => profile.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Post>(entity =>
        {
            entity.HasKey(post => post.Id);
            entity.Property(post => post.AuthorId).IsRequired();
            entity.Property(post => post.Kind).HasConversion<int>();
            entity.Property(post => post.Status).HasConversion<int>();
            entity.Property(post => post.Title).HasMaxLength(160);
            entity.Property(post => post.Slug).HasMaxLength(180).IsRequired();
            entity.Property(post => post.Summary).HasMaxLength(500);
            entity.Property(post => post.EmbedProvider).HasMaxLength(40);
            entity.Property(post => post.EmbedUrl).HasMaxLength(1000);
            entity.Property(post => post.EmbedId).HasMaxLength(200);
            entity.Property(post => post.CoverImageUrl).HasMaxLength(1000);
            entity.HasIndex(post => new { post.AuthorId, post.Slug }).IsUnique();
            entity.HasIndex(post => new { post.Status, post.PublishedAt, post.Id });
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(post => post.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Tag>(entity =>
        {
            entity.HasKey(tag => tag.Id);
            entity.Property(tag => tag.Name).HasMaxLength(80).IsRequired();
            entity.Property(tag => tag.Slug).HasMaxLength(100).IsRequired();
            entity.HasIndex(tag => tag.Slug).IsUnique();
        });

        modelBuilder.Entity<PostTag>(entity =>
        {
            entity.HasKey(postTag => new { postTag.PostId, postTag.TagId });
            entity.HasOne(postTag => postTag.Post)
                .WithMany(post => post.PostTags)
                .HasForeignKey(postTag => postTag.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(postTag => postTag.Tag)
                .WithMany(tag => tag.PostTags)
                .HasForeignKey(postTag => postTag.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Comment>(entity =>
        {
            entity.HasKey(comment => comment.Id);
            entity.Property(comment => comment.AuthorId).IsRequired();
            entity.Property(comment => comment.Body).HasMaxLength(2000).IsRequired();
            entity.Property(comment => comment.Status).HasConversion<int>();
            entity.HasIndex(comment => new { comment.PostId, comment.CreatedAt });
            entity.HasOne(comment => comment.Post)
                .WithMany(post => post.Comments)
                .HasForeignKey(comment => comment.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(comment => comment.ParentComment)
                .WithMany(comment => comment.Replies)
                .HasForeignKey(comment => comment.ParentCommentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(comment => comment.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PostLike>(entity =>
        {
            entity.HasKey(like => new { like.PostId, like.UserId });
            entity.HasOne(like => like.Post)
                .WithMany(post => post.Likes)
                .HasForeignKey(like => like.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(like => like.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Follow>(entity =>
        {
            entity.HasKey(follow => new { follow.FollowerId, follow.FolloweeId });
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(follow => follow.FollowerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(follow => follow.FolloweeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
