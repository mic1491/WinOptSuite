using WinOptSuite.Core.Services;

namespace WinOptSuite.Core.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void AllLocales_HaveIdenticalNonEmptyKeySets()
    {
        var loc = new LocalizationService();
        var zh = loc.GetDictionary("zh-TW");
        var ja = loc.GetDictionary("ja-JP");
        var en = loc.GetDictionary("en-US");

        var zhKeys = zh.Keys.OrderBy(k => k).ToList();
        var jaKeys = ja.Keys.OrderBy(k => k).ToList();
        var enKeys = en.Keys.OrderBy(k => k).ToList();

        Assert.Equal(zhKeys, jaKeys);
        Assert.Equal(zhKeys, enKeys);

        foreach (var (lang, dict) in new[] { ("zh-TW", zh), ("ja-JP", ja), ("en-US", en) })
        {
            foreach (var kv in dict)
            {
                Assert.False(string.IsNullOrWhiteSpace(kv.Value), $"Blank localization value in {lang} for key '{kv.Key}'");
            }
        }
    }

    [Fact]
    public void AllCatalogKeys_ExistInEveryLocale()
    {
        var loc = new LocalizationService();
        foreach (var lang in LocalizationService.Languages)
        {
            var dict = loc.GetDictionary(lang);
            foreach (var tweak in TweakCatalog.All)
            {
                Assert.True(dict.ContainsKey(tweak.TitleKey), $"Missing {tweak.TitleKey} in {lang}");
                Assert.True(dict.ContainsKey(tweak.DescriptionKey), $"Missing {tweak.DescriptionKey} in {lang}");
            }

            foreach (var appx in AppxCatalog.RemovableEntries)
            {
                Assert.True(dict.ContainsKey(appx.DisplayNameKey), $"Missing {appx.DisplayNameKey} in {lang}");
                Assert.True(dict.ContainsKey(appx.DescriptionKey), $"Missing {appx.DescriptionKey} in {lang}");
                Assert.False(AppxCatalog.IsProtected(appx.PackageNamePrefix), $"Protected package leaked into removable list: {appx.PackageNamePrefix}");
            }
        }
    }

    [Fact]
    public void SetLanguage_RaisesEventAndTranslates()
    {
        var loc = new LocalizationService("zh-TW");
        bool fired = false;
        loc.LanguageChanged += (_, _) => fired = true;

        Assert.Equal("安全版", loc.T("mode.safe.title"));
        loc.SetLanguage("ja-JP");
        Assert.True(fired);
        Assert.Equal("安全版", loc.T("mode.safe.title"));
        loc.SetLanguage("en-US");
        Assert.Equal("Safe Mode", loc.T("mode.safe.title"));
    }

    [Fact]
    public void AllLocales_ContainNoNonBmpSurrogateEmojis()
    {
        // WinForms GDI labels render non-BMP UTF-16 surrogate pairs (e.g. U+1FA7A stethoscope) as two tofu boxes (□□).
        var loc = new LocalizationService();
        foreach (var lang in LocalizationService.Languages)
        {
            var dict = loc.GetDictionary(lang);
            foreach (var kv in dict)
            {
                bool hasSurrogate = kv.Value.Any(char.IsSurrogate);
                Assert.False(hasSurrogate, $"Non-BMP surrogate emoji found in {lang} key '{kv.Key}': {kv.Value}");
            }
        }
    }
}
