using System.Globalization;
using System.Resources;

namespace VolFix.Resources;

internal sealed class UiText
{
    private static readonly ResourceManager Strings = new("VolFix.Resources.Strings", typeof(UiText).Assembly);
    public static IReadOnlyList<string> Languages { get; } = ["en", "zh-Hans"];

    private readonly CultureInfo culture;
    public string Language { get; }

    public UiText(string? language, CultureInfo systemLanguage)
    {
        Language = language is not null && Languages.Contains(language) ? language : "system";
        culture = Language == "system" ? systemLanguage : CultureInfo.GetCultureInfo(Language);
    }

    public string this[string key] => Strings.GetString(key, culture)
        ?? throw new MissingManifestResourceException($"Missing UI string '{key}'.");

    public string Format(string key, params object[] args) => string.Format(culture, this[key], args);

    public string Delay(int milliseconds) => milliseconds == 0
        ? this["Immediate"] : Format("Seconds", milliseconds / 1000d);

    public string LanguageName(string language) => language == "system"
        ? this["FollowSystem"] : Strings.GetString("LanguageName", CultureInfo.GetCultureInfo(language))!;
}
