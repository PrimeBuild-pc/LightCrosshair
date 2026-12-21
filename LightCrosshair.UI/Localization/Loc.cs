using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace LightCrosshair.UI.Localization;

/// <summary>
/// Bindable string source. Bindings listen to <see cref="Version"/> so a language
/// change refreshes every string without restarting.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private readonly ResourceManager _resources = new("LightCrosshair.UI.Resources.Strings", typeof(Loc).Assembly);
    private CultureInfo _culture = CultureInfo.GetCultureInfo("en");
    private string _language = "en";

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? Changed;

    public int Version { get; private set; }

    public string Language => _language;

    /// <summary>Hebrew, Arabic and Persian mirror the whole window.</summary>
    public System.Windows.FlowDirection FlowDirection =>
        _culture.TextInfo.IsRightToLeft ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;

    /// <summary>Segoe UI covers Latin, Cyrillic, Vietnamese, Arabic and Hebrew; the CJK face must follow the language.</summary>
    public string UiFontFamily => "Segoe UI Variable, Segoe UI, " + _culture.Name switch
    {
        "zh-Hant" => "Microsoft JhengHei UI, Microsoft YaHei UI",
        "ja" => "Yu Gothic UI, Microsoft YaHei UI",
        "ko" => "Malgun Gothic, Microsoft YaHei UI",
        _ => "Microsoft YaHei UI, Yu Gothic UI, Malgun Gothic",
    };

    public string this[string key]
    {
        get
        {
            if (string.IsNullOrEmpty(key)) return "";
            return _resources.GetString(key, _culture) ?? key;
        }
    }

    public string Format(string key, params object[] args) => string.Format(_culture, this[key], args);

    public void Apply(string? language)
    {
        var requested = string.IsNullOrWhiteSpace(language) ? "auto" : language;
        var culture = Resolve(requested);
        if (requested == _language && culture.Name == _culture.Name) return;
        _language = requested;
        _culture = culture;
        Version++;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FlowDirection)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UiFontFamily)));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public static CultureInfo Resolve(string language)
    {
        if (!string.Equals(language, "auto", StringComparison.OrdinalIgnoreCase))
        {
            try { return CultureInfo.GetCultureInfo(language); }
            catch (CultureNotFoundException) { return CultureInfo.GetCultureInfo("en"); }
        }

        return CultureInfo.GetCultureInfo(ContractInfo.MatchLanguage(CultureInfo.CurrentUICulture.Name));
    }
}
