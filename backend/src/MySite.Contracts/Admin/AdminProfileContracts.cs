namespace MySite.Contracts.Admin;

/// <summary>One locale's version of the owner profile, for the administration panel.</summary>
/// <param name="Headline">The one-line description of the owner.</param>
/// <param name="About">The body of the "about me" text.</param>
public sealed record AdminProfileTranslation(string Headline, string About);

/// <summary>The owner profile with every stored translation, for the administration panel.</summary>
/// <param name="Translations">The stored translations keyed by locale code. An absent locale is a deliberate gap.</param>
public sealed record AdminProfileResponse(IReadOnlyDictionary<string, AdminProfileTranslation> Translations);

/// <summary>A full replacement of the owner profile. The first save creates the profile.</summary>
/// <param name="Translations">The translations to store, keyed by locale code. <c>ru</c> is required; <c>en</c> may be absent.</param>
public sealed record SaveAdminProfileRequest(IReadOnlyDictionary<string, AdminProfileTranslation?>? Translations);
