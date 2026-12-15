using MySite.Contracts.Content;

namespace MySite.Application.Content;

/// <summary>
/// One published project as the public page shows it, together with the keys that place it in the
/// public order and let the next page continue after it.
/// </summary>
/// <param name="Project">The project resolved to the requested locale.</param>
/// <param name="Cursor">The position of this project in the public order.</param>
public sealed record ProjectListItem(ProjectResponse Project, ProjectCursor Cursor);
