namespace LightCrosshair.Contracts;

public static class ContractInfo
{
    /// <summary>Bumped on any breaking change to IPC messages or payloads.</summary>
    public const int ProtocolVersion = 1;

    /// <summary>Schema of %AppData%\LightCrosshair\v2\store.json. v1.x profiles were schema 1-5.</summary>
    public const int StoreSchemaVersion = 6;

    public const int MaxLayers = 8;
    public const int MaxShareCodeLength = 2048;
    public const int MaxImageSidePx = 512;
    public const long MaxImageBytes = 2 * 1024 * 1024;

    public const string CoreExeName = "LightCrosshair.exe";
    public const string UiExeName = "LightCrosshair.UI.exe";
    public const string ReleasesUrl = "https://github.com/PrimeBuild-pc/LightCrosshair/releases/latest";
    public const string CompatibilityUrl = "https://github.com/PrimeBuild-pc/LightCrosshair/blob/main/docs/COMPATIBILITY.md";

    /// <summary>Share code prefix: "LC2:" + base64url(deflate(utf8 json of CrosshairDesign)).</summary>
    public const string ShareCodePrefix = "LC2:";

    /// <summary>"auto" follows the Windows display language, falling back to "en".</summary>
    public static readonly string[] SupportedLanguages =
        ["en", "vi", "zh-Hant", "zh-Hans", "ru", "fr", "de", "he", "ko", "es", "ja", "pl", "pt-BR", "tr", "ar", "id", "it", "fa", "hu", "uk"];

    /// <summary>Maps a Windows culture name to the supported language "auto" shows.</summary>
    public static string MatchLanguage(string cultureName)
    {
        var parts = cultureName.Split('-');
        var language = parts[0].ToLowerInvariant() switch { "iw" => "he", "in" => "id", var other => other };
        if (language == "zh")
            return Array.IndexOf(parts, "Hans") < 0 && parts.Any(p => p is "Hant" or "TW" or "HK" or "MO") ? "zh-Hant" : "zh-Hans";
        if (language == "pt") return "pt-BR";
        return SupportedLanguages.Contains(language) ? language : "en";
    }

    /// <summary>One pipe per interactive Windows session; created with PipeOptions.CurrentUserOnly.</summary>
    public static string PipeName(int windowsSessionId) => $"LightCrosshair.v2.{windowsSessionId}";
}
