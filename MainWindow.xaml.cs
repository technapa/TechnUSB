using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TechnUSB;
public partial class MainWindow : Window
{
    List<DiskVolume> disks = [];
    HashSet<string> hidden = [];
    DiskVolume? selected;
    bool busy, formatting, refreshing;
    CancellationTokenSource? operation;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(10) };
    readonly string settingsPath = Path.Combine(AppSettings.Folder, "preferences.json");
    enum StatusKind { Ok, Busy, Error }
    readonly Dictionary<string, string> reports = [];
    readonly Dictionary<string, string> speedReports = [];
    public MainWindow()
    {
        InitializeComponent();
        var s = App.Settings;
        WindowPlacement.Restore(this, s.WindowLeft, s.WindowTop, s.WindowWidth, s.WindowHeight, s.WindowMaximized);
        UpdateThemeButton();
        // The whole application never needs administrator rights: only formatting and CHKDSK ask for them.
        if (StorageService.IsAdministrator()) AdminNotice.Visibility = Visibility.Visible;
        FooterText.Text = $"TechnUSB {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} · Windows · Édition native";
        try { if (File.Exists(settingsPath)) hidden = JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(settingsPath)) ?? []; } catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { SetStatus("Préférences indisponibles.", StatusKind.Error); }
        Loaded += async (_, _) =>
        {
            await RefreshAsync();
            timer.Tick += async (_, _) => { if (!busy && !refreshing) await RefreshAsync(true); };
            timer.Start();
            if (Environment.GetCommandLineArgs().Contains("--smoke-test"))
            {
                // Screenshots show serial numbers: keep them in the user's temporary folder, not next to the exe.
                string smokeDir = Path.Combine(Path.GetTempPath(), "TechnUSB-smoke-test");
                Directory.CreateDirectory(smokeDir);
                InternalFilter.IsChecked = true;
                ApplyFilter();
                if (DriveList.Items.Count > 0) DriveList.SelectedIndex = 0;
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(this);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var output = File.Create(Path.Combine(smokeDir, "smoke-test.png"))) encoder.Save(output);
                Details.ScrollToEnd();
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                UpdateLayout();
                var bottom = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bottom.Render(this);
                var bottomEncoder = new PngBitmapEncoder(); bottomEncoder.Frames.Add(BitmapFrame.Create(bottom));
                using (var output = File.Create(Path.Combine(smokeDir, "smoke-test-bottom.png"))) bottomEncoder.Save(output);
                File.WriteAllText(Path.Combine(smokeDir, "smoke-test.json"), JsonSerializer.Serialize(new { Volumes = disks.Count, Selected = selected?.Title, DetailsVisible = Details.Visibility.ToString(), FormatEnabled = FormatButton.IsEnabled }));
                Close();
            }
        };
        Closing += OnClosing;
    }
    async Task RefreshAsync(bool background = false)
    {
        if (busy || refreshing) return;
        refreshing = true;
        RefreshButton.IsEnabled = false;
        if (!background) SetStatus("Détection des disques…", StatusKind.Busy);
        try
        {
            var identity = selected?.Identity;
            disks = await StorageService.EnumerateAsync();
            ApplyFilter(identity);
            if (!background) SetStatus(disks.Count == 0 ? "Aucun volume monté détecté." : $"{disks.Count} volume(s) détecté(s). Sélectionnez un disque.");
        }
        catch (Exception ex) { SetStatus(ex.Message, StatusKind.Error); }
        finally { refreshing = false; RefreshButton.IsEnabled = !busy; }
    }
    void ApplyFilter(string? identity = null)
    {
        if (DriveList == null || CatAll == null || HiddenFilter == null || SearchBox == null || InternalFilter == null) return;
        identity ??= selected?.Identity;
        string category = new[] { CatUsbKeys, CatUsbDisks, CatOther }.FirstOrDefault(r => r.IsChecked == true)?.Content?.ToString() ?? "";
        string query = SearchBox.Text.Trim();
        bool Matches(DiskVolume d) => query.Length == 0 || new[] { d.Title, d.Letter, d.Model, d.Vendor, d.FileSystem }.Any(v => v.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        var visible = disks.Where(d => (InternalFilter.IsChecked == true || d.External) && (HiddenFilter.IsChecked == true || !hidden.Contains(d.Identity)) && (category.Length == 0 || d.Category == category) && Matches(d)).OrderBy(d => d.Category).ThenBy(d => d.Title).ToList();
        DriveList.ItemsSource = visible;
        DriveList.SelectedItem = visible.FirstOrDefault(d => d.Identity == identity);
        VolumeCount.Text = visible.Count.ToString();
        int hiddenCount = disks.Count(d => hidden.Contains(d.Identity));
        BannerMeta.Text = $"{disks.Count} volume(s) détecté(s) · {visible.Count} affiché(s)" + (hiddenCount > 0 ? $" · {hiddenCount} masqué(s)" : "");
        EmptyStateText.Text = visible.Count == 0 ? "Aucun disque ne correspond aux filtres. Branchez un support externe ou affichez tous les disques." : "Sélectionnez un disque dans la liste.";
    }
    void Drive_Changed(object sender, SelectionChangedEventArgs e)
    {
        selected = DriveList.SelectedItem as DiskVolume;
        Details.Visibility = selected == null ? Visibility.Collapsed : Visibility.Visible;
        EmptyState.Visibility = selected == null ? Visibility.Visible : Visibility.Collapsed;
        if (selected == null) return;
        DriveTitle.Text = selected.Title;
        DriveSubtitle.Text = $"{selected.Model} · {selected.Bus} · {selected.Category}";
        InfoRows.ItemsSource = selected.Fields;
        HideLabel.Text = hidden.Contains(selected.Identity) ? "Réafficher" : "Masquer";
        FormatNotice.Text = selected.CanFormat ? $"Toutes les partitions et toutes les données du disque {selected.DiskNumber} ({DiskVolume.Bytes(selected.DiskSize)}) seront effacées. Une autorisation administrateur sera demandée." : "Formatage désactivé pour ce disque : interne, protégé, inconnu ou en lecture seule.";
        DiagnosticOutput.Text = reports.GetValueOrDefault(selected.Identity, "");
        SpeedOutput.Text = speedReports.GetValueOrDefault(selected.Identity, "");
        UpdateControls();
    }
    void UpdateControls()
    {
        DriveList.IsEnabled = ExternalOnly.IsEnabled = InternalFilter.IsEnabled = CatAll.IsEnabled = CatUsbKeys.IsEnabled = CatUsbDisks.IsEnabled = CatOther.IsEnabled = HiddenFilter.IsEnabled = SearchBox.IsEnabled = HideButton.IsEnabled = !busy;
        RefreshButton.IsEnabled = !busy && !refreshing;
        DiagnosticButton.IsEnabled = SpeedButton.IsEnabled = selected != null && !selected.ReadOnly && !busy;
        TestSize.IsEnabled = !busy;
        FormatControls.IsEnabled = selected?.CanFormat == true && !busy;
        FormatButton.IsEnabled = selected?.CanFormat == true && !busy;
        CancelButton.Visibility = busy && !formatting ? Visibility.Visible : Visibility.Collapsed;
        Progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }
    async Task RunOperation(Func<DiskVolume, IProgress<TestProgress>, CancellationToken, Task> body)
    {
        if (selected == null || busy || refreshing) return;
        var drive = selected;
        busy = true;
        operation = new CancellationTokenSource();
        UpdateControls();
        Progress.Value = 0;
        SetStatus("Vérification du support…", StatusKind.Busy);
        var progress = new Progress<TestProgress>(p => { SetStatus(p.Message, StatusKind.Busy); Progress.Value = p.Percent; });
        try
        {
            await StorageService.RevalidateAsync(drive, operation.Token);
            await body(drive, progress, operation.Token);
            SetStatus("Opération terminée.");
        }
        catch (OperationCanceledException) { SetStatus("Opération annulée. Fichiers temporaires supprimés."); }
        catch (Exception ex) { SetStatus("Échec : " + ex.Message, StatusKind.Error); }
        finally { busy = false; operation.Dispose(); operation = null; UpdateControls(); }
    }
    async void Speed_Click(object sender, RoutedEventArgs e)
    {
        int size = int.Parse(((ComboBoxItem)TestSize.SelectedItem).Tag.ToString()!);
        await RunOperation(async (drive, progress, token) =>
        {
            SpeedOutput.Text = "";
            speedReports.Remove(drive.Identity);
            var result = await Task.Run(() => BenchmarkService.Speed(drive.Root, size, progress, token), token);
            SpeedOutput.Text = result.ToString();
            speedReports[drive.Identity] = result.ToString();
        });
    }
    async void Diagnostic_Click(object sender, RoutedEventArgs e)
    {
        await RunOperation(async (drive, progress, token) =>
        {
            DiagnosticOutput.Text = "";
            void Append(string text) { DiagnosticOutput.AppendText(text + "\n\n"); reports[drive.Identity] = DiagnosticOutput.Text; }
            Append($"Diagnostic — {drive.Title}\n{DateTime.Now:g}");
            progress.Report(new("Vérification du système de fichiers (lecture seule)…", 0));
            var check = await StorageService.CheckAsync(drive, token);
            Append(check.Code == 0 ? "CHKDSK : aucune erreur signalée."
                : check.Code == StorageService.CheckRefused ? "CHKDSK non effectué : l’autorisation administrateur a été refusée. Le reste du diagnostic continue."
                : "CHKDSK n’a pas confirmé un état sain. Consultez le détail. Code : " + check.Code);
            Append(check.Output);
            await StorageService.RevalidateAsync(drive, token);
            var latency = await Task.Run(() => BenchmarkService.Latency(drive.Root, progress, token), token);
            Append(latency.ToString());
            var speed = await Task.Run(() => BenchmarkService.Speed(drive.Root, 256, progress, token), token);
            Append(speed.ToString());
            if (drive.UsbMaxMBps > 0)
                Append(Math.Max(speed.Read, speed.Write) < drive.UsbMaxMBps * 0.2
                    ? "Débit faible par rapport à la liaison USB. Le support, le câble, le port ou le contrôleur peuvent limiter les performances."
                    : "Débit cohérent avec la liaison USB détectée.");
            Append("Ces mesures décrivent les performances du support. Elles ne constituent pas un test complet de capacité ni de santé matérielle.");
        });
    }
    async void Format_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null || busy || refreshing) return;
        var drive = selected;
        string fs = ((ComboBoxItem)FormatChoice.SelectedItem).Content.ToString()!;
        string label = VolumeName.Text.Trim();
        try
        {
            StorageService.ValidateFormat(drive, fs, label);
            if (!ConfirmErase(drive, fs)) return;
            busy = formatting = true;
            UpdateControls();
            SetStatus("Formatage en cours. Ne débranchez pas le disque…", StatusKind.Busy);
            await StorageService.RevalidateAsync(drive, CancellationToken.None);
            int code = await StorageService.FormatAsync(drive, fs, label);
            if (code == 0) SetStatus("Formatage terminé."); else SetStatus("Formatage interrompu ou échoué. Vérifiez l’état du disque avant de l’utiliser.", StatusKind.Error);
            reports.Remove(drive.Identity); speedReports.Remove(drive.Identity);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { SetStatus("Autorisation administrateur annulée."); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "TechnUSB", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { busy = formatting = false; UpdateControls(); await RefreshAsync(true); }
    }
    bool ConfirmErase(DiskVolume drive, string fs)
    {
        var dialog = new Window
        {
            Title = "Confirmer l’effacement du disque", Owner = this, Width = 540, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, FontFamily = (FontFamily)FindResource("UiFont"), FontSize = 12.5
        };
        dialog.SetResourceReference(BackgroundProperty, "PanelBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextBrush");
        var root = new DockPanel();
        var footer = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(24, 14, 24, 14) };
        footer.SetResourceReference(Border.BackgroundProperty, "PanelAltBrush");
        footer.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
        DockPanel.SetDock(footer, Dock.Bottom);
        var panel = new StackPanel { Margin = new Thickness(24, 22, 24, 20) };
        var title = new TextBlock { Text = $"Effacer entièrement le disque {drive.DiskNumber} ?", FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var body = new TextBlock { Text = $"{drive.Model}\n{drive.Title} · {DiskVolume.Bytes(drive.DiskSize)}\n\nTOUTES les partitions et données de ce disque seront supprimées et remplacées par un volume {fs} en GPT.\n\nPour confirmer, saisissez EFFACER {drive.DiskNumber} :", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 12) };
        body.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var input = new TextBox { Height = 32, FontSize = 13 };
        panel.Children.Add(title); panel.Children.Add(body); panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Annuler", IsCancel = true, Margin = new Thickness(0, 0, 8, 0), Style = (Style)FindResource("TnDialogButton") };
        var confirm = new Button { Content = "Effacer définitivement", IsEnabled = false, Padding = new Thickness(16, 7, 16, 7), Style = (Style)FindResource("TnDangerButton") };
        input.TextChanged += (_, _) => confirm.IsEnabled = input.Text == $"EFFACER {drive.DiskNumber}";
        confirm.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(cancel); buttons.Children.Add(confirm);
        footer.Child = buttons;
        root.Children.Add(footer); root.Children.Add(panel);
        dialog.Content = root;
        dialog.Loaded += (_, _) => input.Focus();
        return dialog.ShowDialog() == true;
    }
    async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
    void Filter_Click(object sender, RoutedEventArgs e) => ApplyFilter();
    void Search_Changed(object sender, TextChangedEventArgs e) => ApplyFilter();
    void Open_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null) return;
        // Full path: never an explorer.exe found in the application folder or the search path.
        var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false };
        start.ArgumentList.Add(selected.Root);
        Process.Start(start)?.Dispose();
    }
    void Hide_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null) return;
        if (!hidden.Add(selected.Identity)) hidden.Remove(selected.Identity);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            File.WriteAllText(settingsPath, JsonSerializer.Serialize(hidden));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { SetStatus("Préférences non enregistrées : " + ex.Message, StatusKind.Error); }
        ApplyFilter();
    }
    void CopyInfo_Click(object sender, RoutedEventArgs e) { if (selected != null) Clipboard.SetText(selected.Information); }
    void CopyDiagnostic_Click(object sender, RoutedEventArgs e) { if (DiagnosticOutput.Text.Length > 0) Clipboard.SetText(DiagnosticOutput.Text); }
    void CopySpeed_Click(object sender, RoutedEventArgs e) { if (selected != null && SpeedOutput.Text.Length > 0) Clipboard.SetText(selected.Title + "\n" + SpeedOutput.Text); }
    void Cancel_Click(object sender, RoutedEventArgs e) => operation?.Cancel();
    void SetStatus(string text, StatusKind kind = StatusKind.Ok)
    {
        Status.Text = text;
        Status.ToolTip = text;
        StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, kind switch { StatusKind.Busy => "AccentBrush", StatusKind.Error => "DangerBrush", _ => "SuccessBrush" });
    }
    void UpdateThemeButton()
    {
        ThemeLabel.Text = App.IsDark ? "Thème clair" : "Thème sombre";
        ThemeIcon.Data = (Geometry)FindResource(App.IsDark ? "IcoSun" : "IcoMoon");
    }
    void Theme_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.Theme = App.IsDark ? "light" : "dark";
        App.ApplyTheme(App.Settings);
        App.Settings.Save();
        UpdateThemeButton();
    }
    void Settings_Click(object sender, RoutedEventArgs e)
    {
        new SettingsWindow { Owner = this }.ShowDialog();
        UpdateThemeButton();
    }
    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (busy) { e.Cancel = true; if (!formatting) { operation?.Cancel(); SetStatus("Annulation en cours. Fermez la fenêtre après la fin de l’opération.", StatusKind.Busy); } else SetStatus("Attendez la fin du formatage avant de fermer.", StatusKind.Busy); return; }
        timer.Stop();
        if (Environment.GetCommandLineArgs().Contains("--smoke-test")) return;
        var bounds = WindowPlacement.Capture(this);
        if (bounds.IsEmpty || bounds.Width <= 0) return;
        var s = App.Settings;
        (s.WindowLeft, s.WindowTop, s.WindowWidth, s.WindowHeight) = (bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        s.WindowMaximized = WindowState == WindowState.Maximized;
        s.Save();
    }
}
