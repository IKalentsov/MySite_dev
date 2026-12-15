namespace MySite.Contracts.Admin;

/// <summary>One locale's version of a portfolio project, for the administration panel.</summary>
/// <param name="Title">The project's name.</param>
/// <param name="Summary">A short description of the project.</param>
public sealed record AdminProjectTranslation(string Title, string Summary);

/// <summary>A portfolio project with every translation and the ordered stack, including drafts.</summary>
/// <param name="Id">The stable identifier the administration panel edits by.</param>
/// <param name="Link">A link to the repository or to a live demo. Unique among stored projects.</param>
/// <param name="Year">The year the project was made.</param>
/// <param name="SortOrder">The position inside the year.</param>
/// <param name="IsPublished">Whether the project is visible on the public page.</param>
/// <param name="Stack">The technologies in display order.</param>
/// <param name="Translations">The stored translations keyed by locale code.</param>
/// <param name="CreatedAtUtc">The moment the project was created, in UTC.</param>
/// <param name="UpdatedAtUtc">The moment the project was last saved, in UTC.</param>
public sealed record AdminProjectResponse(
    Guid Id,
    string Link,
    int Year,
    int SortOrder,
    bool IsPublished,
    IReadOnlyList<string> Stack,
    IReadOnlyDictionary<string, AdminProjectTranslation> Translations,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

/// <summary>Every stored portfolio project, drafts included, in the public order.</summary>
/// <param name="Items">The projects ordered by year descending, then sort order, then identifier.</param>
public sealed record AdminProjectListResponse(IReadOnlyList<AdminProjectResponse> Items);

/// <summary>Creates a new portfolio project. A new project is always a draft until it is published explicitly.</summary>
/// <param name="Link">A link to the repository or to a live demo.</param>
/// <param name="Year">The year the project was made.</param>
/// <param name="SortOrder">The position inside the year.</param>
/// <param name="Stack">The technologies in display order; an empty list is allowed.</param>
/// <param name="Translations">The translations keyed by locale code. <c>ru</c> is required; <c>en</c> may be absent.</param>
public sealed record CreateAdminProjectRequest(
    string? Link,
    int Year,
    int SortOrder,
    IReadOnlyList<string?>? Stack,
    IReadOnlyDictionary<string, AdminProjectTranslation?>? Translations);

/// <summary>A full replacement of a portfolio project, its translations and its stack.</summary>
/// <param name="Link">A link to the repository or to a live demo.</param>
/// <param name="Year">The year the project was made.</param>
/// <param name="SortOrder">The position inside the year.</param>
/// <param name="IsPublished">Whether the project is visible on the public page.</param>
/// <param name="Stack">The technologies in display order; an empty list is allowed.</param>
/// <param name="Translations">The translations keyed by locale code. <c>ru</c> is required; <c>en</c> may be absent.</param>
public sealed record SaveAdminProjectRequest(
    string? Link,
    int Year,
    int SortOrder,
    bool IsPublished,
    IReadOnlyList<string?>? Stack,
    IReadOnlyDictionary<string, AdminProjectTranslation?>? Translations);
