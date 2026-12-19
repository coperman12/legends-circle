using LegendsCircle.Core.Media;

namespace LegendsCircle.Core.Club;

public sealed class MemorabiliaItem : CreditedPhoto
{
    public int Id { get; init; }
    public string Slug { get; init; } = "";
    public string Title { get; init; } = "";
    public string Body { get; init; } = "";
    public string Era { get; init; } = "";

    /// <summary>The viewer has already asked about this item.</summary>
    public bool Requested { get; init; }
}

public enum MemorabiliaRequestResult
{
    UnknownItem,
    AlreadyRequested,
    Added,
}

public interface IMemorabiliaCatalog
{
    Task<IReadOnlyList<MemorabiliaItem>> ListAsync(string userId, string culture, CancellationToken cancellationToken = default);

    Task<MemorabiliaRequestResult> RequestAsync(string slug, string userId, CancellationToken cancellationToken = default);
}
