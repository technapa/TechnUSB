using System.Windows;
using System.Windows.Media;

namespace TechnUSB;
public partial class App : Application
{
    bool reporting;
    public static AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Settings = AppSettings.Load();
        ApplyTheme(Settings);
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TechnUSB-error.log"), args.Exception + "\n");
            if (reporting || e.Args.Contains("--smoke-test")) { Shutdown(1); return; }
            reporting = true;
            MessageBox.Show(args.Exception.Message, "TechnUSB", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        };
    }

    public static bool IsDark => string.Equals(Settings.Theme, "dark", StringComparison.OrdinalIgnoreCase);

    // Applique le thème (clair/sombre) puis les couleurs de contraste choisies dans les Paramètres.
    public static void ApplyTheme(AppSettings s) => ApplyTheme(s.Theme, s.AccentColor, s.BannerColor, s.AccentTextColor);

    public static void ApplyTheme(string theme, string? accentHex, string? bannerHex, string? accentTextHex)
    {
        bool isDark = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase);
        ApplyBasePalette(isDark);
        var res = Current.Resources;

        if (TryParseColor(accentHex, out var accent))
        {
            res["AccentBrush"] = Solid(accent);
            res["AccentHoverBrush"] = Solid(Mix(accent, Colors.Black, isDark ? 0.12 : 0.18));
            var panel = ((SolidColorBrush)res["PanelBrush"]).Color;
            res["AccentSoftBrush"] = Solid(Mix(panel, accent, isDark ? 0.28 : 0.13));
            res["AccentTextBrush"] = Solid(ReadableOn(accent));
        }

        // Couleur imposée pour le texte et les icônes sur l'accent (ex. orange + blanc)
        if (TryParseColor(accentTextHex, out var accentText))
            res["AccentTextBrush"] = Solid(accentText);

        if (TryParseColor(bannerHex, out var banner))
        {
            // Bandeau personnalisé : texte blanc/noir selon le contraste, méta atténuée, filet décalé de 10 %
            bool lightBanner = ReadableOn(banner) != Colors.White;
            var text = lightBanner ? Color.FromRgb(0x1C, 0x24, 0x30) : Colors.White;
            var shift = lightBanner ? Colors.Black : Colors.White;
            res["BannerBrush"] = Solid(banner);
            res["BannerTextBrush"] = Solid(text);
            res["BannerMutedBrush"] = Solid(Mix(text, banner, 0.30));
            res["BannerBorderBrush"] = Solid(Mix(banner, shift, 0.10));
            res["BannerButtonBrush"] = Solid(Colors.Transparent);
            res["BannerButtonHoverBrush"] = Solid(Mix(banner, shift, 0.12));
        }
    }

    public static bool TryParseColor(string? hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        string h = hex.Trim();
        if (!h.StartsWith('#')) h = "#" + h;
        if (h.Length != 7) return false;
        try { color = (Color)ColorConverter.ConvertFromString(h); return true; }
        catch (FormatException) { return false; }
    }

    public static string NormalizeColor(string? text) => TryParseColor(text, out var c) ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : "";

    static double Luminance(Color c)
    {
        static double Lin(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    // Blanc ou noir selon le meilleur contraste (WCAG)
    static Color ReadableOn(Color bg)
    {
        double l = Luminance(bg);
        return 1.05 / (l + 0.05) >= (l + 0.05) / 0.05 ? Colors.White : Color.FromRgb(0x16, 0x18, 0x1D);
    }

    static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));

    static SolidColorBrush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static SolidColorBrush Hex(string hex) => Solid((Color)ColorConverter.ConvertFromString(hex));

    static void ApplyBasePalette(bool isDark)
    {
        var res = Current.Resources;
        string[] keys = ["BgBrush", "PanelBrush", "PanelAltBrush", "PanelHoverBrush", "TextBrush", "MutedBrush", "BorderBrushKey", "BorderStrongBrush",
            "AccentBrush", "AccentHoverBrush", "AccentSoftBrush", "AccentTextBrush", "SuccessBrush", "SuccessSoftBrush", "DangerBrush", "DangerSoftBrush",
            "WarningBrush", "WarningSoftBrush", "BannerBrush", "BannerTextBrush", "BannerMutedBrush", "BannerBorderBrush", "PillBrush", "PillHoverBrush",
            "CardBorderBrush", "DialogBorderBrush"];
        string[] light = ["#EEF1F5", "#FFFFFF", "#F5F7FA", "#EAEEF4", "#1C2430", "#5C6878", "#D4DCE6", "#B8C4D4",
            "#0F62FE", "#0043CE", "#E0EDFF", "#FFFFFF", "#198038", "#DEFBE6", "#DA1E28", "#FFD7D9",
            "#EA670C", "#FFF1E6", "#F5F7FA", "#1C2430", "#5C6878", "#E3E8EF", "#F0F2F5", "#E3E7ED",
            "#E3E8EF", "#CFD7E2"];
        string[] dark = ["#16191E", "#20252D", "#1B1F26", "#2A313C", "#E6ECF5", "#94A3B8", "#2E3744", "#3E4A5B",
            "#3B82F6", "#2563EB", "#1E3A5F", "#FFFFFF", "#22C55E", "#143824", "#EF4444", "#3F1A1D",
            "#F97316", "#3D2412", "#1B1F26", "#E6ECF5", "#94A3B8", "#2E3744", "#2A303A", "#353C48",
            "#2E3744", "#3E4A5B"];
        var values = isDark ? dark : light;
        for (int i = 0; i < keys.Length; i++) res[keys[i]] = Hex(values[i]);
        res["BannerButtonBrush"] = Solid(Colors.Transparent);
        var bannerBase = isDark ? Color.FromRgb(0x1B, 0x1F, 0x26) : Color.FromRgb(0xF5, 0xF7, 0xFA);
        res["BannerButtonHoverBrush"] = Solid(Mix(bannerBase, isDark ? Colors.White : Colors.Black, 0.12));
    }
}
