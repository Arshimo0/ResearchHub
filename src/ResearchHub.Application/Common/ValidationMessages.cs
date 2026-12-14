using System.Globalization;
using System.Text.RegularExpressions;
using FluentValidation;

namespace ResearchHub.Application.Common;

/// <summary>
/// Replaces FluentValidation's default wording with messages written for the people using the app.
/// The library keeps these settings in global state, so <see cref="Configure"/> runs once, at startup.
/// </summary>
public static class ValidationMessages
{
    private static readonly object Gate = new();
    private static bool _configured;

    // Property names that read badly when split into words, or that mean something more specific to a user.
    private static readonly Dictionary<string, string> FriendlyNames = new()
    {
        ["DoiOrUrl"] = "DOI or URL",
        ["PdfReference"] = "PDF link",
        ["UserId"] = "User",
        ["Content"] = "Note",
        ["Query"] = "Search text",
    };

    // The library looks its wording up by these keys. A key that matches nothing is silently ignored,
    // which is why the tests pin the exact output for each one.
    private static readonly Dictionary<string, string> Messages = new()
    {
        ["NotEmptyValidator"] = "{PropertyName} is required.",
        ["NotNullValidator"] = "{PropertyName} is required.",
        ["MaximumLengthValidator"] = "{PropertyName} can be at most {MaxLength} characters.",
        ["MinimumLengthValidator"] = "{PropertyName} must be at least {MinLength} characters.",
        ["EmailValidator"] = "Enter a valid email address.",
        ["EnumValidator"] = "{PropertyName} is not one of the allowed values.",
        ["PredicateValidator"] = "{PropertyName} is not valid.",
    };

    public static void Configure()
    {
        lock (Gate)
        {
            if (_configured) return;

            // Without this the library picks its wording from the machine's language, and it ships
            // translations for dozens of them. The app is English, so say so.
            ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("en");

            var languageManager =
                (FluentValidation.Resources.LanguageManager)ValidatorOptions.Global.LanguageManager;

            foreach (var (key, message) in Messages)
                languageManager.AddTranslation("en", key, message);

            ValidatorOptions.Global.DisplayNameResolver = (_, member, _) =>
                member is null ? null : DisplayName(member.Name);

            _configured = true;
        }
    }

    /// <summary>"DisplayName" becomes "Display name", unless the name has a friendlier form.</summary>
    internal static string DisplayName(string propertyName)
    {
        if (FriendlyNames.TryGetValue(propertyName, out var friendly)) return friendly;

        var words = Regex.Replace(propertyName, "(?<=[a-z0-9])(?=[A-Z])", " ");
        return words.Length == 0 ? words : string.Concat(words[..1], words[1..].ToLowerInvariant());
    }
}