using System.Globalization;
using MySite.Domain.Content;

namespace MySite.Application.Content;

/// <summary>
/// The single server-side truth for content field rules. The seed validator and the admin write
/// scenarios both enforce these limits and messages, so the same content cannot be accepted by one
/// path and rejected by another.
/// </summary>
public static class ContentRules
{
    public const int MaxHeadlineLength = 200;
    public const int MaxTitleLength = 200;
    public const int MaxSummaryLength = 500;
    public const int MaxLinkLength = 500;
    public const int MaxStackItemLength = 100;

    /// <summary>Returns the error message for a required text, or null when the value is valid.</summary>
    /// <param name="value">The text to validate.</param>
    /// <param name="maxLength">The maximum length, or null when no maximum applies.</param>
    /// <param name="label">The human-readable name of the field used in the message.</param>
    public static string? ValidateText(string? value, int? maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return EmptyMessage(label);
        }

        if (maxLength is not null && value.Length > maxLength.Value)
        {
            return MaxLengthMessage(label, maxLength.Value);
        }

        return null;
    }

    /// <summary>Returns the error message for one stack item, or null when it is valid.</summary>
    /// <param name="value">The stack item text.</param>
    /// <param name="label">The human-readable name of the item used in the message.</param>
    public static string? ValidateStackItem(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return EmptyMessage(label);
        }

        if (value.Length > MaxStackItemLength)
        {
            return MaxLengthMessage(label, MaxStackItemLength);
        }

        return null;
    }

    /// <summary>Whether the link is an absolute URI with the http or https scheme.</summary>
    /// <param name="link">The link to check.</param>
    public static bool IsHttpLink(string? link) =>
        !string.IsNullOrWhiteSpace(link)
        && Uri.TryCreate(link, UriKind.Absolute, out var uri)
        && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal));

    /// <summary>The canonical message for an empty required text.</summary>
    /// <param name="label">The human-readable name of the field.</param>
    public static string EmptyMessage(string label) => $"The {label} is empty.";

    /// <summary>The canonical message for a text over its limit.</summary>
    /// <param name="label">The human-readable name of the field.</param>
    /// <param name="maxLength">The limit that was exceeded.</param>
    public static string MaxLengthMessage(string label, int maxLength) =>
        $"The {label} exceeds the maximum length of {maxLength.ToString(CultureInfo.InvariantCulture)} characters.";

    /// <summary>The canonical message for a link that is not an absolute http or https URI.</summary>
    /// <param name="link">The rejected link.</param>
    public static string HttpLinkMessage(string link) =>
        $"The project link '{link}' must be an absolute URI with the http or https scheme.";

    /// <summary>The supported locale codes as they appear in messages.</summary>
    public static string SupportedLocales => string.Join(", ", Locale.All.Select(locale => locale.Value));

    /// <summary>Whether a translation dictionary contains a translation for the given locale.</summary>
    /// <typeparam name="T">The translation value type.</typeparam>
    /// <param name="translations">Translations keyed by locale code.</param>
    /// <param name="target">The locale to look for.</param>
    public static bool HasLocale<T>(IReadOnlyDictionary<string, T>? translations, Locale target) =>
        translations is not null
        && translations.Keys.Any(key => Locale.TryParse(key, out var locale) && locale == target);
}
