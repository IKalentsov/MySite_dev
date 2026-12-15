namespace MySite.Web.Configuration;

/// <summary>The sign-in settings of the owner admin panel, bound from the "Admin" section.</summary>
public sealed class AdminLoginOptions
{
    /// <summary>The configuration section the options are bound from.</summary>
    public const string SectionName = "Admin";

    /// <summary>The default number of sign-in attempts allowed per client address per minute.</summary>
    public const int DefaultLoginAttemptsPerMinute = 10;

    /// <summary>The number of sign-in attempts allowed per client address per minute.</summary>
    public int LoginAttemptsPerMinute { get; set; } = DefaultLoginAttemptsPerMinute;
}
