namespace Stayora.Domain;

public sealed class BlogPost
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Slug { get; init; }
    public required string Title { get; set; }
    public required string Excerpt { get; set; }
    public required string Body { get; set; }
    public string SeoTitle { get; set; } = "";
    public string SeoDescription { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PublishedAt { get; set; }
}
