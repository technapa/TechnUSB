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
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("Impossible de lancer l’outil Windows.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException) { try { process.Kill(true); } catch (InvalidOperationException) { } await process.WaitForExitAsync(); throw; }
        return (process.ExitCode, (await stdout + "\n" + await stderr).Trim());
    }
    public static async Task<List<DiskVolume>> EnumerateAsync(CancellationToken token = default)
    {
        var result = await RunAsync(PowerShell, ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(AppContext.BaseDirectory, "Scripts", "Inventory.ps1")], token);
        if (result.Code != 0) throw new IOException("Détection des disques impossible.\n" + result.Output);
        var disks = JsonSerializer.Deserialize<List<DiskVolume>>(result.Output.TrimStart('\uFEFF')) ?? [];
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
    public static async Task<(int Code, string Output)> CheckAsync(DiskVolume drive, CancellationToken token)
    {
        // No /F, /R, /X or /scan: read-only check, no repair or scheduled repair.
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "chkdsk.exe");
        var script = "$OutputEncoding=[Console]::OutputEncoding=[Text.Encoding]::UTF8; & '" + path.Replace("'", "''") + "' " + drive.Letter + ":; exit $LASTEXITCODE";
        return await RunAsync(PowerShell, ["-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script))], token);
    }
    public static void ValidateFormat(DiskVolume disk, string fileSystem, string name)
    {
        if (!disk.CanFormat) throw new InvalidOperationException("Formatage refusé : disque interne, protégé, inconnu ou en lecture seule.");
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
        var request = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { disk.DiskNumber, disk.DiskId, disk.Serial, disk.DiskSize, FileSystem = fileSystem, Name = name })));
        var start = new ProcessStartInfo(PowerShell) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        start.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + Path.Combine(AppContext.BaseDirectory, "Scripts", "Format.ps1") + "\" -Request " + request;
        using var process = Process.Start(start) ?? throw new IOException("Impossible de lancer le formatage.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
}
