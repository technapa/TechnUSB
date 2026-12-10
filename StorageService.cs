using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace TechnUSB;
public static class StorageService
{
    public static string PowerShell => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
    public static async Task<(int Code, string Output)> RunAsync(string exe, IEnumerable<string> args, CancellationToken token)
    {
        var result = await RunSplitAsync(exe, args, token);
        return (result.Code, (result.StdOut + "\n" + result.StdErr).Trim());
    }
    static async Task<(int Code, string StdOut, string StdErr)> RunSplitAsync(string exe, IEnumerable<string> args, CancellationToken token)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("Impossible de lancer l’outil Windows.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch (InvalidOperationException) { } await process.WaitForExitAsync(); throw; }
        return (process.ExitCode, await stdout, await stderr);
    }
    static readonly TimeSpan InventoryTimeout = TimeSpan.FromSeconds(90);
    public static async Task<List<DiskVolume>> EnumerateAsync(CancellationToken token = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(InventoryTimeout);
        (int Code, string StdOut, string StdErr) result;
        try { result = await RunSplitAsync(PowerShell, ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(AppContext.BaseDirectory, "Scripts", "Inventory.ps1")], limit.Token); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new IOException("Détection des disques trop longue (plus de 90 s). Réessayez avec Actualiser."); }
        if (result.Code != 0) throw new IOException("Détection des disques impossible.\n" + (result.StdOut + "\n" + result.StdErr).Trim());
        // Only standard output is JSON: a warning written to standard error must not break the inventory.
        var disks = JsonSerializer.Deserialize<List<DiskVolume>>(result.StdOut.Trim().TrimStart('\uFEFF')) ?? [];
        // The letter is later used in command lines and paths: accept exactly one ASCII letter, whatever the script returned.
        disks = disks.Where(d => IsDriveLetter(d.Letter)).ToList();
        await Task.Run(() => { foreach (var disk in disks.Where(d => d.Bus == "USB")) UsbInfoService.Enrich(disk); }, token);
        return disks;
    }
    public static async Task RevalidateAsync(DiskVolume expected, CancellationToken token)
    {
        var current = (await EnumerateAsync(token)).SingleOrDefault(x => x.Letter == expected.Letter);
        if (current == null || current.Identity != expected.Identity || current.DiskNumber != expected.DiskNumber || current.Size != expected.Size)
            throw new IOException("Le disque a changé ou a été débranché. Actualisez la liste avant de continuer.");
        if (current.ReadOnly) throw new IOException("Ce volume est en lecture seule.");
    }
    public const int CheckRefused = -1223;
    // CHKDSK needs administrator rights: only this read-only step is elevated, never the whole application.
    public static async Task<(int Code, string Output)> CheckAsync(DiskVolume drive, CancellationToken token)
    {
        if (!IsDriveLetter(drive.Letter)) throw new ArgumentException("Lettre de lecteur invalide.");
        string id = Guid.NewGuid().ToString("N");
        string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value ?? throw new IOException("Compte Windows inconnu.");
        var start = new ProcessStartInfo(PowerShell) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var arg in CheckArguments(drive.Letter, id, sid, validateOnly: false)) start.ArgumentList.Add(arg);
        Process? process;
        try { process = Process.Start(start); }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return (CheckRefused, "Autorisation administrateur refusée : CHKDSK n’a pas été lancé."); }
        using (process)
        {
            if (process == null) throw new IOException("Impossible de lancer CHKDSK.");
            try { await process.WaitForExitAsync(token); }
            catch (OperationCanceledException) { try { process.Kill(); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { } throw; }
            string report = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", $"TechnUSB-chkdsk-{id}.txt");
            string text;
            try { text = File.ReadAllText(report, Encoding.UTF8).Trim(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { text = "Rapport CHKDSK indisponible."; }
            try { File.Delete(report); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return (process.ExitCode, text);
        }
    }
    public static string[] CheckArguments(string letter, string id, string sid, bool validateOnly)
    {
        if (!IsDriveLetter(letter) || !System.Text.RegularExpressions.Regex.IsMatch(id, "^[0-9a-f]{32}$") || !System.Text.RegularExpressions.Regex.IsMatch(sid, @"^S-1-\d+(-\d+){1,14}$"))
            throw new ArgumentException("Paramètres CHKDSK invalides.");
        var command = "& {\n" + EmbeddedScript("TechnUSB.Check.ps1") + "\n} -Letter '" + letter + "' -Token '" + id + "' -UserSid '" + sid + "'" + (validateOnly ? " -ValidateOnly" : "");
        return ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(command))];
    }
    public static bool IsAdministrator() => new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    public static bool IsDriveLetter(string? letter) => letter is { Length: 1 } && letter[0] is >= 'A' and <= 'Z';
    public static void ValidateFormat(DiskVolume disk, string fileSystem, string name)
    {
        if (!disk.CanFormat) throw new InvalidOperationException("Formatage refusé : disque interne, protégé, inconnu ou en lecture seule.");
        if (string.IsNullOrWhiteSpace(disk.VolumeId) || (string.IsNullOrWhiteSpace(disk.Serial) && string.IsNullOrWhiteSpace(disk.PnpId)))
            throw new InvalidOperationException("Formatage refusé : identité du disque ou du volume incomplète.");
        if (fileSystem is not ("FAT32" or "exFAT" or "NTFS")) throw new ArgumentException("Format non pris en charge.");
        int max = fileSystem == "FAT32" ? 11 : fileSystem == "exFAT" ? 15 : 32;
        if (string.IsNullOrWhiteSpace(name) || name.Length > max || name.Any(c => c < 32 || "\\/:*?\"<>|+.,;=[]".Contains(c)))
            throw new ArgumentException($"Nom invalide : 1 à {max} caractères, sans caractères spéciaux.");
        if (fileSystem == "FAT32" && disk.DiskSize > 32L * 1024 * 1024 * 1024)
            throw new ArgumentException("Le formatage FAT32 est limité ici à 32 Gio. Choisissez exFAT pour ce disque.");
    }
    public static async Task<int> FormatAsync(DiskVolume disk, string fileSystem, string name)
    {
        ValidateFormat(disk, fileSystem, name);
        // Values are serialized, never interpolated as executable PowerShell code.
        var request = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { disk.DiskNumber, disk.DiskId, disk.Serial, disk.DiskSize, disk.VolumeId, disk.PnpId, Created = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), FileSystem = fileSystem, Name = name })));
        var start = new ProcessStartInfo(PowerShell) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        // The elevated script travels inside the command line: no file of the application folder runs as administrator.
        foreach (var arg in FormatArguments(request, validateOnly: false)) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("Impossible de lancer le formatage.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
    public static string[] FormatArguments(string request, bool validateOnly)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(request, "^[A-Za-z0-9+/]+={0,2}$")) throw new ArgumentException("Demande de formatage invalide.");
        var command = "& {\n" + EmbeddedScript("TechnUSB.Format.ps1") + "\n} -Request '" + request + "'" + (validateOnly ? " -ValidateOnly" : "");
        return ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(command))];
    }
    static string EmbeddedScript(string name)
    {
        using var stream = typeof(StorageService).Assembly.GetManifestResourceStream(name) ?? throw new IOException("Script absent de l’application : " + name);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
