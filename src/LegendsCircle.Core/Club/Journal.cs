using LegendsCircle.Core.Media;

namespace LegendsCircle.Core.Club;

public class ArticleCard : CreditedPhoto
{
    public string Slug { get; init; } = "";
    public string Title { get; init; } = "";
    public string Summary { get; init; } = "";
    public string PlayerSlug { get; init; } = "";
    public string PlayerName { get; init; } = "";
    public string? VideoId { get; init; }
    public DateTime PublishedOn { get; init; }
}

public sealed class Article : ArticleCard
{
    public string Body { get; init; } = "";
    public string SourceUrl { get; init; } = "";
    public string? VideoChannel { get; init; }
    public bool VideoEmbeddable { get; init; }
}

public interface IJournal
{
    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<ArticleCard>> ListAsync(string culture, int? playerId = null, int take = 100, CancellationToken cancellationToken = default);

    Task<Article?> FindAsync(string slug, string culture, CancellationToken cancellationToken = default);
}
