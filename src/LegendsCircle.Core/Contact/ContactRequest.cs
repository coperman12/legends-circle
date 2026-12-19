namespace LegendsCircle.Core.Contact;

public static class ContactTopics
{
    public const string General = "general";
    public const string Membership = "membership";
    public const string Partnership = "partnership";
    public const string Press = "press";

    public static readonly IReadOnlyList<string> All = [General, Membership, Partnership, Press];
}

public sealed record ContactRequest(string Name, string Email, string Topic, string Message, string Culture);

public interface IContactRequestRepository
{
    Task<int> AddAsync(ContactRequest request, CancellationToken cancellationToken = default);
}
