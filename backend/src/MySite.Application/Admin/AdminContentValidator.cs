using MySite.Application.Content;
using MySite.Contracts.Admin;
using MySite.Domain.Content;

namespace MySite.Application.Admin;

/// <summary>
/// Validates admin content writes with the same <see cref="ContentRules"/> the seed validator uses.
/// Errors are keyed by the request's JSON path so the client can place each one beside its field.
/// </summary>
internal static class AdminContentValidator
{
    internal static Dictionary<string, string[]> ValidateProfile(SaveAdminProfileRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var translations = request.Translations;

        if (translations is null || translations.Count == 0)
        {
            Add(errors, "translations", "At least one translation is required.");
            return errors;
        }

        var seenLocales = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (localeKey, translation) in translations)
        {
            if (!Locale.TryParse(localeKey, out var locale) || locale is null)
            {
                Add(
                    errors,
                    $"translations.{localeKey}",
                    $"Unknown locale '{localeKey}'. Supported locales: {ContentRules.SupportedLocales}.");
                continue;
            }

            var localeValue = locale.Value;

            if (!seenLocales.Add(localeValue))
            {
                Add(errors, $"translations.{localeValue}", $"Duplicate locale '{localeValue}'.");
                continue;
            }

            if (translation is null)
            {
                Add(errors, $"translations.{localeValue}", $"The '{localeValue}' translation is null.");
                continue;
            }

            AddIfPresent(
                errors,
                $"translations.{localeValue}.headline",
                ContentRules.ValidateText(
                    translation.Headline,
                    ContentRules.MaxHeadlineLength,
                    $"profile headline ({localeValue})"));
            AddIfPresent(
                errors,
                $"translations.{localeValue}.about",
                ContentRules.ValidateText(
                    translation.About,
                    null,
                    $"profile about text ({localeValue})"));
        }

        if (!ContentRules.HasLocale(translations, Locale.Ru))
        {
            Add(errors, "translations.ru", "The Russian translation is required.");
        }

        return errors;
    }

    internal static Dictionary<string, string[]> ValidateProject(
        string? link,
        IReadOnlyList<string?>? stack,
        IReadOnlyDictionary<string, AdminProjectTranslation?>? translations)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(link))
        {
            Add(errors, "link", "The project link is empty.");
        }
        else if (link.Length > ContentRules.MaxLinkLength)
        {
            Add(errors, "link", ContentRules.MaxLengthMessage("project link", ContentRules.MaxLinkLength));
        }
        else if (!ContentRules.IsHttpLink(link))
        {
            Add(errors, "link", ContentRules.HttpLinkMessage(link));
        }

        if (stack is null)
        {
            Add(errors, "stack", "The project stack is required. Send an empty list to clear it.");
        }
        else
        {
            for (var index = 0; index < stack.Count; index++)
            {
                AddIfPresent(
                    errors,
                    $"stack[{index}]",
                    ContentRules.ValidateStackItem(stack[index], $"stack item at position {index}"));
            }
        }

        ValidateProjectTranslations(errors, translations);
        return errors;
    }

    private static void ValidateProjectTranslations(
        Dictionary<string, string[]> errors,
        IReadOnlyDictionary<string, AdminProjectTranslation?>? translations)
    {
        if (translations is null || translations.Count == 0)
        {
            Add(errors, "translations", "At least one translation is required.");
            return;
        }

        var seenLocales = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (localeKey, translation) in translations)
        {
            if (!Locale.TryParse(localeKey, out var locale) || locale is null)
            {
                Add(
                    errors,
                    $"translations.{localeKey}",
                    $"Unknown locale '{localeKey}'. Supported locales: {ContentRules.SupportedLocales}.");
                continue;
            }

            var localeValue = locale.Value;

            if (!seenLocales.Add(localeValue))
            {
                Add(errors, $"translations.{localeValue}", $"Duplicate locale '{localeValue}'.");
                continue;
            }

            if (translation is null)
            {
                Add(errors, $"translations.{localeValue}", $"The '{localeValue}' translation is null.");
                continue;
            }

            AddIfPresent(
                errors,
                $"translations.{localeValue}.title",
                ContentRules.ValidateText(
                    translation.Title,
                    ContentRules.MaxTitleLength,
                    $"project title ({localeValue})"));
            AddIfPresent(
                errors,
                $"translations.{localeValue}.summary",
                ContentRules.ValidateText(
                    translation.Summary,
                    ContentRules.MaxSummaryLength,
                    $"project summary ({localeValue})"));
        }

        if (!ContentRules.HasLocale(translations, Locale.Ru))
        {
            Add(errors, "translations.ru", "The Russian translation is required.");
        }
    }

    private static void Add(Dictionary<string, string[]> errors, string key, string message) =>
        errors[key] = [message];

    private static void AddIfPresent(Dictionary<string, string[]> errors, string key, string? message)
    {
        if (message is not null)
        {
            Add(errors, key, message);
        }
    }
}