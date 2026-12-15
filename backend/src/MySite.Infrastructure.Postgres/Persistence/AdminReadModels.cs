using MySite.Domain.Content;

namespace MySite.Infrastructure.Postgres.Persistence;

internal sealed record ProfileTranslationReadRow(Locale Locale, string Headline, string About);

internal sealed record ProjectTranslationReadRow(Locale Locale, string Title, string Summary);

internal sealed record ProfileReadRow(List<ProfileTranslationReadRow> Translations);

internal sealed record ProjectReadRow(
    Guid Id,
    string Link,
    int Year,
    int SortOrder,
    bool IsPublished,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    List<ProjectTranslationReadRow> Translations,
    List<string> Stack);
