using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using VolFix.Core;
using Xunit;

namespace VolFix.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void OldSettingsFollowSystemAndLanguageRoundTripsWithoutLosingDevices()
    {
        const string old = """{"Devices":["speaker"],"Enabled":false,"ResumeDelayMs":1500}""";
        var settings = JsonSerializer.Deserialize<Preferences>(old)!;
        Assert.Equal("system", settings.Language);
        var updated = settings with { Language = "zh-Hans" };
        var saved = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(updated))!;
        Assert.Equal("zh-Hans", saved.Language);
        Assert.True(saved.Includes("speaker"));
        Assert.False(saved.Enabled);
        Assert.Equal(1500, saved.ResumeDelayMs);
    }

    [Fact]
    public void EveryTranslationHasTheSameKeysAndFormatArgumentsAsEnglish()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "Resources");
        var original = ReadStrings(Path.Combine(folder, "Strings.resx"));
        var translations = Directory.GetFiles(folder, "Strings.*.resx");
        Assert.Contains(Path.Combine(folder, "Strings.zh-Hans.resx"), translations);
        foreach (string file in translations)
        {
            var translated = ReadStrings(file);
            Assert.Equal(original.Keys.Order(), translated.Keys.Order());
            foreach (var (key, value) in original)
                Assert.True(Arguments(value).SequenceEqual(Arguments(translated[key])),
                    $"{Path.GetFileName(file)} has different format arguments for {key}");
        }
    }

    private static Dictionary<string, string> ReadStrings(string file)
    {
        var strings = XDocument.Load(file).Root!.Elements("data")
            .ToDictionary(entry => entry.Attribute("name")!.Value, entry => entry.Element("value")!.Value);
        Assert.NotEmpty(strings);
        foreach (var (key, text) in strings)
        {
            Assert.False(string.IsNullOrWhiteSpace(text), $"{Path.GetFileName(file)} has an empty {key}");
            CompositeFormat.Parse(text);
        }
        return strings;
    }

    private static IEnumerable<string> Arguments(string text) =>
        Regex.Matches(text, @"(?<!\{)\{(\d+)").Select(match => match.Groups[1].Value).Order();
}
