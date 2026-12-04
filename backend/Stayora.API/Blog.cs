using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Stayora.Application;
using Stayora.Domain;
using Stayora.Infrastructure;

namespace Stayora.API;

public record BlogInput(string Slug, string Title, string Excerpt, string Body, string? SeoTitle, string? SeoDescription);
public record BlogSummary(string Slug, string Title, string Excerpt, DateTimeOffset PublishedAt, DateTimeOffset UpdatedAt);
public record BlogDetail(string Slug, string Title, string Excerpt, string Body, string SeoTitle, string SeoDescription,
    DateTimeOffset PublishedAt, DateTimeOffset UpdatedAt);
public record BlogEditor(Guid Id, string Slug, string Title, string Excerpt, string Body, string SeoTitle, string SeoDescription,
    DateTimeOffset? PublishedAt, DateTimeOffset UpdatedAt);

public static class BlogEndpoints
{
    public static void MapBlog(this RouteGroupBuilder api)
    {
        var blog = api.MapGroup("/blog").WithTags("Blog");
        blog.MapGet("/", async (int? page, StayoraDb db) => await Access.PageAsync(
            db.BlogPosts.AsNoTracking().Where(p => p.PublishedAt != null)
                .OrderByDescending(p => p.PublishedAt).ThenBy(p => p.Id)
                .Select(p => new BlogSummary(p.Slug, p.Title, p.Excerpt, p.PublishedAt!.Value, p.UpdatedAt)), page, 9, p => p));
        blog.MapGet("/{slug}", async (string slug, StayoraDb db) =>
        {
            var p = await db.BlogPosts.AsNoTracking().SingleOrDefaultAsync(p => p.Slug == slug && p.PublishedAt != null)
                ?? throw ApiError.Missing();
            return new BlogDetail(p.Slug, p.Title, p.Excerpt, p.Body, p.SeoTitle, p.SeoDescription, p.PublishedAt!.Value, p.UpdatedAt);
        });

        var admin = api.MapGroup("/admin/blog").WithTags("Blog yönetimi")
            .RequireAuthorization(p => p.RequireRole(Access.Admins.Split(',')));
        admin.MapGet("/", async (int? page, StayoraDb db) => await Access.PageAsync(
            db.BlogPosts.AsNoTracking().OrderByDescending(p => p.UpdatedAt).ThenBy(p => p.Id)
                .Select(p => new { p.Id, p.Title, p.Slug, p.PublishedAt, p.UpdatedAt }), page, 12, p => p));
        admin.MapGet("/{id:guid}", async (Guid id, StayoraDb db) => View(await FindAsync(db, id)));
        admin.MapPost("/", async (BlogInput input, StayoraDb db, Access access, HttpContext context) =>
        {
            if (input.Slug is not { Length: > 0 and <= 120 } ||
                !Regex.IsMatch(input.Slug, "^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.NonBacktracking))
                throw ApiError.Invalid("Bağlantı adında küçük harf, rakam ve kısa çizgi kullanın.");
            var post = new BlogPost { Slug = input.Slug, Title = "", Excerpt = "", Body = "" };
            Apply(post, input);
            db.BlogPosts.Add(post);
            access.Audit(context, "BlogCreated", "BlogPost", post.Id, post.Slug);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/admin/blog/{post.Id}", View(post));
        });
        admin.MapPut("/{id:guid}", async (Guid id, BlogInput input, StayoraDb db, Access access, HttpContext context) =>
        {
            var post = await FindAsync(db, id);
            if (post.Slug != input.Slug) throw ApiError.Invalid("Mevcut yazının bağlantı adı değiştirilemez.");
            Apply(post, input);
            access.Audit(context, "BlogEdited", "BlogPost", post.Id, post.Slug);
            await db.SaveChangesAsync();
            return View(post);
        });
        admin.MapPatch("/{id:guid}/publication", async (Guid id, bool published, StayoraDb db, Access access, HttpContext context) =>
        {
            var post = await FindAsync(db, id);
            if (published == post.PublishedAt.HasValue) return View(post);
            post.UpdatedAt = DateTimeOffset.UtcNow;
            post.PublishedAt = published ? post.UpdatedAt : null;
            access.Audit(context, published ? "BlogPublished" : "BlogUnpublished", "BlogPost", post.Id, post.Slug);
            await db.SaveChangesAsync();
            return View(post);
        });
    }

    private static async Task<BlogPost> FindAsync(StayoraDb db, Guid id) =>
        await db.BlogPosts.FindAsync(id) ?? throw ApiError.Missing();
    private static BlogEditor View(BlogPost p) =>
        new(p.Id, p.Slug, p.Title, p.Excerpt, p.Body, p.SeoTitle, p.SeoDescription, p.PublishedAt, p.UpdatedAt);

    private static void Apply(BlogPost post, BlogInput input)
    {
        post.Title = Required(input.Title, 120, "Başlık");
        post.Excerpt = Required(input.Excerpt, 200, "Özet");
        post.Body = Required(input.Body, 20000, "Yazı");
        post.SeoTitle = Optional(input.SeoTitle, 65, "SEO başlığı");
        post.SeoDescription = Optional(input.SeoDescription, 160, "SEO açıklaması");
        post.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string Required(string? value, int limit, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) throw ApiError.Invalid($"{label} zorunludur.");
        return Optional(value, limit, label);
    }

    private static string Optional(string? value, int limit, string label)
    {
        var trimmed = value?.Trim() ?? "";
        if (trimmed.Length > limit) throw ApiError.Invalid($"{label} en fazla {limit} karakter olabilir.");
        return trimmed;
    }
}
