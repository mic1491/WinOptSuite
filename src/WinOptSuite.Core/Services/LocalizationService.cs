using System.Reflection;
using System.Text.Json;

namespace WinOptSuite.Core.Services;

public interface ILocalizationService
{
    string CurrentLanguage { get; }
    IReadOnlyList<string> SupportedLanguages { get; }
    event EventHandler? LanguageChanged;
    void SetLanguage(string languageCode);
    string T(string key, params object[] args);
    IReadOnlyDictionary<string, string> GetDictionary(string languageCode);
}

public sealed class LocalizationService : ILocalizationService
{
    public static readonly IReadOnlyList<string> Languages = new[] { "zh-TW", "ja-JP", "en-US" };

    private readonly Dictionary<string, Dictionary<string, string>> _dictionaries = new(StringComparer.OrdinalIgnoreCase);
    private string _currentLanguage = "zh-TW";

    public LocalizationService(string? initialLanguage = null)
    {
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var lang in Languages)
        {
            string resourceName = $"WinOptSuite.Core.Resources.i18n.{lang}.json";
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Missing embedded localization resource: {resourceName}");
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? throw new InvalidOperationException($"Failed to parse localization resource: {resourceName}");
            _dictionaries[lang] = dict;
        }

        if (!string.IsNullOrWhiteSpace(initialLanguage) && _dictionaries.ContainsKey(initialLanguage!))
        {
            _currentLanguage = initialLanguage!;
        }
    }

    public string CurrentLanguage => _currentLanguage;
    public IReadOnlyList<string> SupportedLanguages => Languages;
    public event EventHandler? LanguageChanged;

    public void SetLanguage(string languageCode)
    {
        if (!_dictionaries.ContainsKey(languageCode))
        {
            languageCode = "zh-TW";
        }

        if (string.Equals(_currentLanguage, languageCode, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _currentLanguage = languageCode;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string T(string key, params object[] args)
    {
        string? template = null;
        if (_dictionaries.TryGetValue(_currentLanguage, out var currentDict) && currentDict.TryGetValue(key, out var val))
        {
            template = val;
        }
        else if (_dictionaries.TryGetValue("en-US", out var fallbackDict) && fallbackDict.TryGetValue(key, out var fb))
        {
            template = fb;
        }

        if (template is null)
        {
            return key;
        }

        if (args.Length == 0)
        {
            return template;
        }

        try
        {
            return string.Format(template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    public IReadOnlyDictionary<string, string> GetDictionary(string languageCode) =>
        _dictionaries.TryGetValue(languageCode, out var dict)
            ? dict
            : throw new ArgumentException($"Unsupported language: {languageCode}", nameof(languageCode));
}
