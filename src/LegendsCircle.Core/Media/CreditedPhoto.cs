namespace LegendsCircle.Core.Media;

/// <summary>Anything shown with a real photo. The credit travels with the photo, so a page cannot forget it.</summary>
public abstract class CreditedPhoto
{
    public string? PhotoFile { get; init; }
    public string? PhotoSourceUrl { get; init; }
    public string? PhotoAuthor { get; init; }
    public string? PhotoLicense { get; init; }
    public string? PhotoLicenseUrl { get; init; }
}

/// <summary>A row on the credits page.</summary>
public sealed class MediaCredit : CreditedPhoto;

public interface IMediaCredits
{
    /// <summary>Every photo that does not belong to a player, for the credits page.</summary>
    Task<IReadOnlyList<MediaCredit>> ListAsync(CancellationToken cancellationToken = default);
}
