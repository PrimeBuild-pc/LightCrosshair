using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Resources;
using LightCrosshair.Core;
using Xunit;

namespace LightCrosshair.Tests;

public class LocalizationTests
{
    public static TheoryData<string> Languages => new(LightCrosshair.Contracts.ContractInfo.SupportedLanguages);

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryCoreLocaleContainsEveryKey(string language)
    {
        var resources = new ResourceManager("LightCrosshair.Resources.Strings", typeof(CoreStrings).Assembly);
        var baseline = resources.GetResourceSet(CultureInfo.InvariantCulture, true, true)!.Cast<DictionaryEntry>().Select(e => (string)e.Key).Order().ToArray();
        var translated = resources.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false)!.Cast<DictionaryEntry>().Select(e => (string)e.Key).Order().ToArray();
        Assert.Equal(baseline, translated);
        foreach (string key in baseline) Assert.False(string.IsNullOrWhiteSpace(CoreStrings.Get(language, key, "Example", "1", "2", "3")));
        Assert.Contains("Example", CoreStrings.Get(language, "SuggestGame", "Example"));
        var english = resources.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
        var local = resources.GetResourceSet(CultureInfo.GetCultureInfo(language), true, false)!;
        foreach (string key in baseline) Assert.Equal(Placeholders(english.GetString(key)!), Placeholders(local.GetString(key)!));
    }
    private static string Placeholders(string value) =>
        string.Join(",", System.Text.RegularExpressions.Regex.Matches(value, @"\{\d+[^}]*\}").Select(match => match.Value).Order());

    [Fact]
    public void CoreDoesNotReferenceWpf()
    {
        var references = typeof(Program).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Assert.DoesNotContain("PresentationFramework", references); Assert.DoesNotContain("PresentationCore", references);
    }
}
