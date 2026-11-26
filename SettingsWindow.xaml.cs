using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TechnUSB;

public partial class SettingsWindow : Window
{
    readonly AppSettings settings = App.Settings;
    bool saved, loading = true;

    public SettingsWindow()
    {
        InitializeComponent();
        WindowPlacement.Restore(this, settings.SettingsLeft, settings.SettingsTop, settings.SettingsWidth, settings.SettingsHeight, settings.SettingsMaximized);
        (App.IsDark ? ThemeDark : ThemeLight).IsChecked = true;
        AccentBox.Text = settings.AccentColor;
        AccentTextBox.Text = settings.AccentTextColor;
        BannerBox.Text = settings.BannerColor;
        loading = false;
        Closing += (_, _) =>
        {
            var b = WindowPlacement.Capture(this);
            if (b.IsEmpty || b.Width <= 0) return;
            (settings.SettingsLeft, settings.SettingsTop, settings.SettingsWidth, settings.SettingsHeight) = (b.Left, b.Top, b.Width, b.Height);
            settings.SettingsMaximized = WindowState == WindowState.Maximized;
            if (!saved) settings.Save(); // seule la position est enregistrée
        };
        // Fermeture sans enregistrer : revenir aux couleurs enregistrées
        Closed += (_, _) => { if (!saved) App.ApplyTheme(settings); };
    }

    string SelectedTheme => ThemeDark.IsChecked == true ? "dark" : "light";

    void Preview()
    {
        if (loading) return;
        App.ApplyTheme(SelectedTheme, App.NormalizeColor(AccentBox.Text), App.NormalizeColor(BannerBox.Text), App.NormalizeColor(AccentTextBox.Text));
    }

    void Theme_Checked(object sender, RoutedEventArgs e) => Preview();

    void ColorBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box)
        {
            bool ok = string.IsNullOrWhiteSpace(box.Text) || App.TryParseColor(box.Text, out _);
            box.SetResourceReference(BorderBrushProperty, ok ? "BorderBrushKey" : "DangerBrush");
        }
        Preview();
    }

    void AccentSwatch_Click(object sender, RoutedEventArgs e) { if (sender is Button { Tag: string hex }) AccentBox.Text = hex; }
    void AccentTextSwatch_Click(object sender, RoutedEventArgs e) { if (sender is Button { Tag: string hex }) AccentTextBox.Text = hex; }
    void BannerSwatch_Click(object sender, RoutedEventArgs e) { if (sender is Button { Tag: string hex }) BannerBox.Text = hex; }
    void ResetColors_Click(object sender, RoutedEventArgs e) => AccentBox.Text = AccentTextBox.Text = BannerBox.Text = "";

    void Save_Click(object sender, RoutedEventArgs e)
    {
        settings.Theme = SelectedTheme;
        settings.AccentColor = App.NormalizeColor(AccentBox.Text);
        settings.AccentTextColor = App.NormalizeColor(AccentTextBox.Text);
        settings.BannerColor = App.NormalizeColor(BannerBox.Text);
        saved = true;
        App.ApplyTheme(settings);
        DialogResult = true; // déclenche Closing : la position est enregistrée avec le reste
        settings.Save();
    }

    void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
