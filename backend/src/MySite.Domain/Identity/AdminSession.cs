namespace MySite.Domain.Identity;

/// <summary>
/// One owner sign-in. The browser holds an opaque token; the database holds only its hash, the
/// moment the session was issued and its absolute expiry.
/// </summary>
public class AdminSession
{
    // Entity Framework materialises through this constructor.
    private AdminSession()
    {
    }

    private AdminSession(
        Guid id,
        Guid ownerAccountId,
        string tokenHash,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        DateTime expiresAtUtc)
    {
        Id = id;
        OwnerAccountId = ownerAccountId;
        TokenHash = tokenHash;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid OwnerAccountId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public static AdminSession Create(
        Guid ownerAccountId,
        string tokenHash,
        DateTime createdAtUtc,
        DateTime expiresAtUtc) =>
        new(Guid.NewGuid(), ownerAccountId, tokenHash, createdAtUtc, createdAtUtc, expiresAtUtc);
}
