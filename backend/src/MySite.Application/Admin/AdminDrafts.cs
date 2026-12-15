using MySite.Domain.Content;

namespace MySite.Application.Admin;

/// <summary>The validated profile content a write scenario asks the store to persist.</summary>
public sealed record ProfileDraft(IReadOnlyList<ProfileText> Texts);

/// <summary>The validated portfolio project content a write scenario asks the store to persist.</summary>
public sealed record ProjectDraft(
    string Link,
    int Year,
    int SortOrder,
    bool IsPublished,
    IReadOnlyList<ProjectText> Texts,
    IReadOnlyList<string> Stack);

/// <summary>How a project create or replace ended.</summary>
public enum AdminWriteStatus
{
    Success,
    NotFound,
    LinkConflict
}

/// <summary>The outcome of a project create or replace.</summary>
public sealed record AdminWriteOutcome(AdminWriteStatus Status, Project? Entity)
{
    public static AdminWriteOutcome Success(Project entity) => new(AdminWriteStatus.Success, entity);

    public static AdminWriteOutcome NotFound() => new(AdminWriteStatus.NotFound, null);

    public static AdminWriteOutcome LinkConflict() => new(AdminWriteStatus.LinkConflict, null);
}
