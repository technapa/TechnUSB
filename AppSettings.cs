using System.IO;
using System.Text.Json;
using System.Windows;

namespace TechnUSB;

/// <summary>Réglages de l'application (thème, couleurs de contraste, position des fenêtres).</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "light";
    public string AccentColor { get; set; } = "";
    public string AccentTextColor { get; set; } = "";
    public string BannerColor { get; set; } = "";

    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public double WindowWidth { get; set; } = double.NaN;
    public double WindowHeight { get; set; } = double.NaN;
    public bool WindowMaximized { get; set; }

    public double SettingsLeft { get; set; } = double.NaN;
    public double SettingsTop { get; set; } = double.NaN;
    public double SettingsWidth { get; set; } = double.NaN;
    public double SettingsHeight { get; set; } = double.NaN;
    public bool SettingsMaximized { get; set; }

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TechnUSB");
    static string FilePath => Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Taille et emplacement des fenêtres (charte TN v2) : restaurés avant l'affichage, recentrés si l'écran a disparu.</summary>
public static class WindowPlacement
{
    public static void Restore(Window window, double left, double top, double width, double height, bool maximized)
    {
        if (double.IsNaN(width) || double.IsNaN(height) || double.IsNaN(left) || double.IsNaN(top)) return;
        var work = SystemParameters.WorkArea;
        double w = Math.Max(window.MinWidth, width), h = Math.Max(window.MinHeight, height);
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                              SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        // La barre de titre doit rester visible ; sinon recentrer sur l'écran principal en gardant la taille
        var titleBar = new Rect(left + 40, top, Math.Max(1, w - 80), 30);
        if (!screen.IntersectsWith(titleBar))
        {
            w = Math.Min(w, work.Width);
            h = Math.Min(h, work.Height);
            left = work.Left + (work.Width - w) / 2;
            top = work.Top + (work.Height - h) / 2;
        }
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = left; window.Top = top; window.Width = w; window.Height = h;
        if (maximized) window.WindowState = WindowState.Maximized;
    }

    /// <summary>Dimensions normales de la fenêtre (RestoreBounds si agrandie ou réduite).</summary>
    public static Rect Capture(Window window) =>
        window.WindowState == WindowState.Normal ? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight) : window.RestoreBounds;
}
