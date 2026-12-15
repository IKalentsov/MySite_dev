namespace MySite.Domain.Identity;

/// <summary>
/// The single owner account of the administration panel. Only the salted password KDF result is
/// stored: neither the password nor a reversible form of it ever reaches the database.
/// </summary>
public class OwnerAccount
{
    // Entity Framework materialises through this constructor.
    private OwnerAccount()
    {
    }

    private OwnerAccount(
        Guid id,
        string passwordHash,
        string passwordSalt,
        int passwordIterations,
        DateTime createdAtUtc,
        DateTime updatedAtUtc)
    {
        Id = id;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        PasswordIterations = passwordIterations;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
    }

    public Guid Id { get; private set; }

    public string PasswordHash { get; private set; } = string.Empty;

    public string PasswordSalt { get; private set; } = string.Empty;

    public int PasswordIterations { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime UpdatedAtUtc { get; private set; }

    public static OwnerAccount Create(
        Guid id,
        string passwordHash,
        string passwordSalt,
        int passwordIterations,
        DateTime createdAtUtc,
        DateTime updatedAtUtc) =>
        new(id, passwordHash, passwordSalt, passwordIterations, createdAtUtc, updatedAtUtc);

    /// <summary>Replaces the stored password KDF result.</summary>
    /// <param name="passwordHash">The Base64-encoded derived key.</param>
    /// <param name="passwordSalt">The Base64-encoded random salt.</param>
    /// <param name="passwordIterations">The number of KDF iterations.</param>
    /// <param name="updatedAtUtc">The moment of the change, in UTC.</param>
    public void ChangePassword(
        string passwordHash,
        string passwordSalt,
        int passwordIterations,
        DateTime updatedAtUtc)
    {
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        PasswordIterations = passwordIterations;
        UpdatedAtUtc = updatedAtUtc;
    }
}
