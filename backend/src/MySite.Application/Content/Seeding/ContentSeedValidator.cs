using System.Globalization;
using MySite.Domain.Content;

namespace MySite.Application.Content.Seeding;

/// <summary>Validation result carrying errors and translation gaps.</summary>
internal sealed record SeedValidation(IReadOnlyList<string> Errors, IReadOnlyList<string> TranslationGaps)
{
    /// <summary>Whether there are no validation errors.</summary>
    internal bool IsValid => Errors.Count == 0;
}

/// <summary>Pure validation of a parsed content file. No I/O, no clock, no database.</summary>
internal static class ContentSeedValidator
{
    /// <summary>Validates the parsed content file against all rules from ADR-0007.</summary>
    /// <param name="file">The parsed content file structure.</param>
    /// <returns>The validation result with errors and translation gaps.</returns>
    internal static SeedValidation Validate(SiteContentFile file)
    {
        var errors = new List<string>();
        var gaps = new List<string>();

        ValidateProfile(file, errors, gaps);
        ValidateProjects(file, errors, gaps);

        return new(errors, gaps);
    }

    private static void ValidateProfile(SiteContentFile file, List<string> errors, List<string> gaps)
    {
        if (file.Profile is null)
        {
            errors.Add("The content file has no profile section.");
            return;
        }

        var translations = file.Profile.Translations;

        if (translations is null || translations.Count == 0)
        {
            errors.Add("The profile has no translations.");
            return;
        }

        foreach (var key in translations.Keys)
        {
            ValidateLocaleKey(key, "profile", null, errors);
        }

        if (!ContentRules.HasLocale(translations, Locale.Default))
        {
            errors.Add(
                $"The profile is missing a translation for the default locale '{Locale.Default.Value}'.");
        }

        foreach (var kvp in translations)
        {
            if (Locale.TryParse(kvp.Key, out var locale) && locale is not null)
            {
                if (kvp.Value is null)
                {
                    errors.Add($"The profile translation for locale '{locale.Value}' is null.");
                    continue;
                }

                ValidateProfileText(locale.Value, kvp.Value.Headline, kvp.Value.About, errors);
            }
        }

        if (!ContentRules.HasLocale(translations, Locale.En))
        {
            gaps.Add("profile (" + Locale.En.Value + ")");
        }
    }

    private static void ValidateProjects(SiteContentFile file, List<string> errors, List<string> gaps)
    {
        var projects = file.Projects;
        if (projects is null || projects.Count == 0)
        {
            return;
        }

        var seenLinks = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < projects.Count; i++)
        {
            var project = projects[i];
            var index = i + 1;

            if (project is null)
            {
                errors.Add($"Project {index.ToString(CultureInfo.InvariantCulture)} is null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(project.Link))
            {
                errors.Add(
                    $"Project {index.ToString(CultureInfo.InvariantCulture)} has an empty link.");
                continue;
            }

            var link = project.Link;

            if (link.Length > ContentRules.MaxLinkLength)
            {
                errors.Add(
                    $"The link of project {index.ToString(CultureInfo.InvariantCulture)} exceeds the maximum length of {ContentRules.MaxLinkLength.ToString(CultureInfo.InvariantCulture)} characters.");
                continue;
            }

            if (!ContentRules.IsHttpLink(link))
            {
                errors.Add(ContentRules.HttpLinkMessage(link));
                continue;
            }

            if (!seenLinks.Add(link))
            {
                errors.Add($"Duplicate project link '{link}'.");
                continue;
            }

            ValidateProject(link, project, errors, gaps);
        }
    }

    private static void ValidateProject(
        string link, ProjectContent project, List<string> errors, List<string> gaps)
    {
        var translations = project.Translations;

        if (translations is null || translations.Count == 0)
        {
            errors.Add($"The project at '{link}' has no translations.");
            return;
        }

        foreach (var key in translations.Keys)
        {
            ValidateLocaleKey(key, "project", link, errors);
        }

        if (!ContentRules.HasLocale(translations, Locale.Default))
        {
            errors.Add(
                $"The project at '{link}' is missing a translation for the default locale '{Locale.Default.Value}'.");
        }

        foreach (var kvp in translations)
        {
            if (Locale.TryParse(kvp.Key, out var locale) && locale is not null)
            {
                if (kvp.Value is null)
                {
                    errors.Add($"The project at '{link}' has a null translation for locale '{locale.Value}'.");
                    continue;
                }

                ValidateProjectText(link, locale.Value, kvp.Value.Title, kvp.Value.Summary, errors);
            }
        }

        if (!ContentRules.HasLocale(translations, Locale.En))
        {
            gaps.Add(link + " (" + Locale.En.Value + ")");
        }

        var stack = project.Stack;
        if (stack != null)
        {
            for (var j = 0; j < stack.Count; j++)
            {
                var message = ContentRules.ValidateStackItem(
                    stack[j],
                    $"project at '{link}' stack item at position {j.ToString(CultureInfo.InvariantCulture)}");
                if (message is not null)
                {
                    errors.Add(message);
                }
            }
        }
    }

    private static void ValidateLocaleKey(
        string key, string entityName, string? link, List<string> errors)
    {
        if (!Locale.TryParse(key, out _))
        {
            var identifier = link is not null ? $"The project at '{link}'" : $"The {entityName}";
            errors.Add($"{identifier} contains an unknown locale '{key}'. Supported locales are: {ContentRules.SupportedLocales}.");
        }
    }

    private static void ValidateProfileText(
        string locale, string? headline, string? about, List<string> errors)
    {
        AddIfPresent(errors, ContentRules.ValidateText(
            headline, ContentRules.MaxHeadlineLength, $"profile's {locale} headline"));
        AddIfPresent(errors, ContentRules.ValidateText(
            about, null, $"profile's {locale} about text"));
    }

    private static void ValidateProjectText(
        string link, string locale, string? title, string? summary, List<string> errors)
    {
        AddIfPresent(errors, ContentRules.ValidateText(
            title, ContentRules.MaxTitleLength, $"project at '{link}' title for locale '{locale}'"));
        AddIfPresent(errors, ContentRules.ValidateText(
            summary, ContentRules.MaxSummaryLength, $"project at '{link}' summary for locale '{locale}'"));
    }

    private static void AddIfPresent(List<string> errors, string? message)
    {
        if (message is not null)
        {
            errors.Add(message);
        }
    }
}
