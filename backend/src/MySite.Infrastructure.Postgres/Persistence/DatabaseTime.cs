namespace MySite.Infrastructure.Postgres.Persistence;

/// <summary>
/// The precision the database column keeps. Normalising the value at the storage boundary keeps
/// in-memory answers equal to what a later read returns, without Application knowing about it.
/// </summary>
internal static class DatabaseTime
{
    internal static DateTime FromUtc(DateTime value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerMicrosecond), DateTimeKind.Utc);
}
