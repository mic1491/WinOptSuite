using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public static class AppxCatalog
{
    /// <summary>
    /// Protected core packages that must never be offered for removal.
    /// </summary>
    public static readonly IReadOnlySet<string> ProtectedPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.WindowsStore",
        "Microsoft.DesktopAppInstaller",
        "Microsoft.VCLibs",
        "Microsoft.NET",
        "Microsoft.UI.Xaml",
        "Microsoft.SecHealthUI",
        "Microsoft.WindowsCalculator",
        "Microsoft.WindowsNotepad",
        "Microsoft.Windows.Photos",
        "Microsoft.WindowsTerminal",
        "Microsoft.ScreenSketch",
        "Microsoft.Paint",
        "Microsoft.StorePurchaseApp",
        "Microsoft.HEIFImageExtension",
        "Microsoft.WebpImageExtension",
        "Microsoft.VP9VideoExtensions",
        "Microsoft.HEVCVideoExtension",
        "Microsoft.WindowsSoundRecorder"
    };

    public static IReadOnlyList<AppxCatalogEntry> RemovableEntries { get; } = new[]
    {
        new AppxCatalogEntry { PackageNamePrefix = "Clipchamp.Clipchamp", DisplayNameKey = "appx.clipchamp.name", DescriptionKey = "appx.clipchamp.desc", Category = "Media", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.BingNews", DisplayNameKey = "appx.bingnews.name", DescriptionKey = "appx.bingnews.desc", Category = "Consumer", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.BingWeather", DisplayNameKey = "appx.bingweather.name", DescriptionKey = "appx.bingweather.desc", Category = "Consumer", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.BingSearch", DisplayNameKey = "appx.bingsearch.name", DescriptionKey = "appx.bingsearch.desc", Category = "Consumer", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.GetHelp", DisplayNameKey = "appx.gethelp.name", DescriptionKey = "appx.gethelp.desc", Category = "Utility", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.Getstarted", DisplayNameKey = "appx.getstarted.name", DescriptionKey = "appx.getstarted.desc", Category = "Consumer", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.MicrosoftOfficeHub", DisplayNameKey = "appx.officehub.name", DescriptionKey = "appx.officehub.desc", Category = "Promo", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.MicrosoftSolitaireCollection", DisplayNameKey = "appx.solitaire.name", DescriptionKey = "appx.solitaire.desc", Category = "Game", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.People", DisplayNameKey = "appx.people.name", DescriptionKey = "appx.people.desc", Category = "Social", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.PowerAutomateDesktop", DisplayNameKey = "appx.powerautomate.name", DescriptionKey = "appx.powerautomate.desc", Category = "Utility", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.Todos", DisplayNameKey = "appx.todos.name", DescriptionKey = "appx.todos.desc", Category = "Productivity", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.WindowsFeedbackHub", DisplayNameKey = "appx.feedbackhub.name", DescriptionKey = "appx.feedbackhub.desc", Category = "Consumer", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.WindowsMaps", DisplayNameKey = "appx.maps.name", DescriptionKey = "appx.maps.desc", Category = "Consumer", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.YourPhone", DisplayNameKey = "appx.yourphone.name", DescriptionKey = "appx.yourphone.desc", Category = "Utility", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.ZuneMusic", DisplayNameKey = "appx.zunemusic.name", DescriptionKey = "appx.zunemusic.desc", Category = "Media", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.ZuneVideo", DisplayNameKey = "appx.zunevideo.name", DescriptionKey = "appx.zunevideo.desc", Category = "Media", RecommendedRemove = true },
        new AppxCatalogEntry { PackageNamePrefix = "MicrosoftCorporationII.QuickAssist", DisplayNameKey = "appx.quickassist.name", DescriptionKey = "appx.quickassist.desc", Category = "Utility", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.XboxGamingOverlay", DisplayNameKey = "appx.xboxoverlay.name", DescriptionKey = "appx.xboxoverlay.desc", Category = "Game", RecommendedRemove = false },
        new AppxCatalogEntry { PackageNamePrefix = "Microsoft.Copilot", DisplayNameKey = "appx.copilot.name", DescriptionKey = "appx.copilot.desc", Category = "Consumer", RecommendedRemove = true }
    };

    public static bool IsProtected(string packageName) =>
        ProtectedPrefixes.Any(p => packageName.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}
