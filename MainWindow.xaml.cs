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
    readonly string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TechnUSB", "preferences.json");
    readonly Dictionary<string, string> reports = [];
    readonly Dictionary<string, string> speedReports = [];
    public MainWindow()
    {
        InitializeComponent();
        try { if (File.Exists(settingsPath)) hidden = JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(settingsPath)) ?? []; } catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { Status.Text = "Préférences indisponibles."; }
        Loaded += async (_, _) =>
        {
            await RefreshAsync();
            timer.Tick += async (_, _) => { if (!busy && !refreshing) await RefreshAsync(true); };
            timer.Start();
            if (Environment.GetCommandLineArgs().Contains("--smoke-test"))
            {
                InternalFilter.IsChecked = true;
                ApplyFilter();
                if (DriveList.Items.Count > 0) DriveList.SelectedIndex = 0;
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(this);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var output = File.Create(Path.Combine(AppContext.BaseDirectory, "smoke-test.png"))) encoder.Save(output);
                Details.ScrollToEnd();
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                UpdateLayout();
                var bottom = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bottom.Render(this);
                var bottomEncoder = new PngBitmapEncoder(); bottomEncoder.Frames.Add(BitmapFrame.Create(bottom));
                using (var output = File.Create(Path.Combine(AppContext.BaseDirectory, "smoke-test-bottom.png"))) bottomEncoder.Save(output);
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke-test.json"), JsonSerializer.Serialize(new { Volumes = disks.Count, Selected = selected?.Title, DetailsVisible = Details.Visibility.ToString(), FormatEnabled = FormatButton.IsEnabled }));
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
        if (!background) Status.Text = "Détection des disques…";
        try
        {
            var identity = selected?.Identity;
            disks = await StorageService.EnumerateAsync();
            ApplyFilter(identity);
            if (!background) Status.Text = disks.Count == 0 ? "Aucun volume monté détecté." : $"{disks.Count} volume(s) détecté(s). Sélectionnez un disque.";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { refreshing = false; RefreshButton.IsEnabled = !busy; }
    }
    void ApplyFilter(string? identity = null)
    {
        if (DriveList == null) return;
        identity ??= selected?.Identity;
        string category = (CategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tous les types";
        var visible = disks.Where(d => (InternalFilter.IsChecked == true || d.External) && (HiddenFilter.IsChecked == true || !hidden.Contains(d.Identity)) && (category == "Tous les types" || d.Category == category)).OrderBy(d => d.Category).ThenBy(d => d.Title).ToList();
        DriveList.ItemsSource = visible;
        DriveList.SelectedItem = visible.FirstOrDefault(d => d.Identity == identity);
        EmptyState.Text = visible.Count == 0 ? "Aucun disque ne correspond aux filtres.\n\nBranchez un support externe ou affichez les disques internes." : "Sélectionnez un disque dans la liste.";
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
        HideButton.Content = hidden.Contains(selected.Identity) ? "Réafficher" : "Masquer";
        FormatNotice.Text = selected.CanFormat ? $"Toutes les partitions et toutes les données du disque {selected.DiskNumber} ({DiskVolume.Bytes(selected.DiskSize)}) seront effacées. Une autorisation administrateur sera demandée." : "Formatage désactivé pour ce disque : interne, protégé, inconnu ou en lecture seule.";
        DiagnosticOutput.Text = reports.GetValueOrDefault(selected.Identity, "");
        SpeedOutput.Text = speedReports.GetValueOrDefault(selected.Identity, "");
        UpdateControls();
    }
    void UpdateControls()
    {
        DriveList.IsEnabled = InternalFilter.IsEnabled = CategoryFilter.IsEnabled = HiddenFilter.IsEnabled = HideButton.IsEnabled = !busy;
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
        Status.Text = "Vérification du support…";
        var progress = new Progress<TestProgress>(p => { Status.Text = p.Message; Progress.Value = p.Percent; });
        try
        {
            await StorageService.RevalidateAsync(drive, operation.Token);
            await body(drive, progress, operation.Token);
            Status.Text = "Opération terminée.";
        }
        catch (OperationCanceledException) { Status.Text = "Opération annulée. Fichiers temporaires supprimés."; }
        catch (Exception ex) { Status.Text = "Échec : " + ex.Message; }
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
            Append(check.Code == 0 ? "CHKDSK : aucune erreur signalée." : "CHKDSK n’a pas confirmé un état sain. Consultez le détail (des droits administrateur peuvent être nécessaires). Code : " + check.Code);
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
            Status.Text = "Formatage en cours. Ne débranchez pas le disque…";
            await StorageService.RevalidateAsync(drive, CancellationToken.None);
            int code = await StorageService.FormatAsync(drive, fs, label);
            Status.Text = code == 0 ? "Formatage terminé." : "Formatage interrompu ou échoué. Vérifiez l’état du disque avant de l’utiliser.";
            reports.Remove(drive.Identity); speedReports.Remove(drive.Identity);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { Status.Text = "Autorisation administrateur annulée."; }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "TechnUSB", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { busy = formatting = false; UpdateControls(); await RefreshAsync(true); }
    }
    bool ConfirmErase(DiskVolume drive, string fs)
    {
        var dialog = new Window { Title = "Confirmer l’effacement du disque", Owner = this, Width = 530, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = $"Effacer entièrement le disque {drive.DiskNumber} ?", FontSize = 23, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = $"{drive.Model}\n{drive.Title} · {DiskVolume.Bytes(drive.DiskSize)}\n\nTOUTES les partitions et données de ce disque seront supprimées et remplacées par un volume {fs} en GPT.\n\nPour confirmer, saisissez EFFACER {drive.DiskNumber} :", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 18, 0, 14) });
        var input = new TextBox(); panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        var cancel = new Button { Content = "Annuler", IsCancel = true };
        var confirm = new Button { Content = "Effacer définitivement", IsEnabled = false, Foreground = Brushes.Firebrick };
        input.TextChanged += (_, _) => confirm.IsEnabled = input.Text == $"EFFACER {drive.DiskNumber}";
        confirm.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(cancel); buttons.Children.Add(confirm); panel.Children.Add(buttons); dialog.Content = panel;
        return dialog.ShowDialog() == true;
    }
    async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();
    void Filter_Click(object sender, RoutedEventArgs e) => ApplyFilter();
    void Category_Changed(object sender, SelectionChangedEventArgs e) => ApplyFilter();
    void Open_Click(object sender, RoutedEventArgs e) { if (selected != null) Process.Start(new ProcessStartInfo("explorer.exe", selected.Root) { UseShellExecute = true }); }
    void Hide_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null) return;
        if (!hidden.Add(selected.Identity)) hidden.Remove(selected.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(hidden));
        ApplyFilter();
    }
    void CopyInfo_Click(object sender, RoutedEventArgs e) { if (selected != null) Clipboard.SetText(selected.Information); }
    void CopyDiagnostic_Click(object sender, RoutedEventArgs e) { if (DiagnosticOutput.Text.Length > 0) Clipboard.SetText(DiagnosticOutput.Text); }
    void CopySpeed_Click(object sender, RoutedEventArgs e) { if (selected != null && SpeedOutput.Text.Length > 0) Clipboard.SetText(selected.Title + "\n" + SpeedOutput.Text); }
    void Cancel_Click(object sender, RoutedEventArgs e) => operation?.Cancel();
    void OnClosing(object? sender, CancelEventArgs e)
    {
        if (busy) { e.Cancel = true; if (!formatting) { operation?.Cancel(); Status.Text = "Annulation en cours. Fermez la fenêtre après la fin de l’opération."; } else Status.Text = "Attendez la fin du formatage avant de fermer."; }
        else timer.Stop();
    }
}
