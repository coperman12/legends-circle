using Dapper;
using LegendsCircle.Core.Contact;
using LegendsCircle.Core.Data;

namespace LegendsCircle.Data;

public sealed class ContactRequestRepository(IDbConnectionFactory connections) : IContactRequestRepository
{
    public async Task<int> AddAsync(ContactRequest request, CancellationToken cancellationToken = default)
    {
        await using var db = await connections.OpenAsync(cancellationToken);
        return await db.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT INTO contact_requests (name, email, topic, message, culture)
            VALUES (@Name, @Email, @Topic, @Message, @Culture);
            SELECT LAST_INSERT_ID();
            """, request, cancellationToken: cancellationToken));
    }
}
