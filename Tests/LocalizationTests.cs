using System.Text;
using System.Text.RegularExpressions;
using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void EveryOfferedLanguageHasACompleteEmbeddedCatalog()
    {
        var english = Localization.ReadLocale(Localization.DefaultLanguage);
        var resources = typeof(Localization).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("AmphetamineNet.Locales.", StringComparison.Ordinal));
        Assert.Equal(Localization.Languages.Select(l => $"AmphetamineNet.Locales.{l.Code}.txt").Order(), resources.Order());
        foreach (var language in Localization.Languages)
        {
            var entries = Localization.ReadLocale(language.Code);
            Assert.Equal(english.Keys.Order(), entries.Keys.Order());
            foreach (var (key, original) in english)
            {
                var text = entries[key];
                Assert.False(string.IsNullOrWhiteSpace(text), $"{language.Code}: {key}");
                Assert.Equal(text.Trim(), text);
                // Avalonia can render Unicode bidi isolates as missing glyphs.
                Assert.DoesNotContain(text, c => c is >= '\u2066' and <= '\u2069');
                Assert.Equal(CompositeFormat.Parse(original).MinimumArgumentCount,
                    CompositeFormat.Parse(text).MinimumArgumentCount);
                Assert.Equal(Arguments(original), Arguments(text));
            }
        }

        static IEnumerable<string> Arguments(string text) =>
            Regex.Matches(text, @"\{[0-9]+\}").Select(m => m.Value).Order();
    }
}
