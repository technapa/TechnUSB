using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace TechnUSB;
public static class BenchmarkService
{
    const int Chunk = 4 * 1024 * 1024;
    const long GiB = 1024L * 1024 * 1024;
    // Space left free during a test: 1 GiB, or 10 % of the volume on volumes under 10 GiB,
    // so a test never fills the system disk or a small stick to the last byte.
    public static long SafetyMargin(long volumeSize) => Math.Min(GiB, volumeSize / 10);
    static void RequireSpace(DriveInfo info, long needed, string message)
    {
        if (info.AvailableFreeSpace < needed + SafetyMargin(info.TotalSize)) throw new IOException(message);
    }
    public static SpeedResult Speed(string root, int mib, IProgress<TestProgress> progress, CancellationToken token)
    {
        if (mib <= 0 || mib > 4096) throw new ArgumentOutOfRangeException(nameof(mib));
        var info = new DriveInfo(Path.GetPathRoot(root)!);
        long total = mib * 1024L * 1024;
        RequireSpace(info, total, $"Espace disponible insuffisant pour ce test : il faut {mib} Mio plus une marge de {SafetyMargin(info.TotalSize) / (1024 * 1024)} Mio laissée libre.");
        if (info.DriveFormat == "FAT32" && total >= uint.MaxValue) throw new IOException("FAT32 limite les fichiers à moins de 4 Gio. Choisissez 1 Gio ou 256 Mio.");
        using var file = new DirectFile(root);
        double Phase(bool writing)
        {
            file.Seek(0);
            var watch = Stopwatch.StartNew();
            long done = 0;
            long lastUpdate = -200;
            while (done < total)
            {
                token.ThrowIfCancellationRequested();
                var bytes = (int)Math.Min(Chunk, total - done);
                file.Transfer(bytes, writing);
                done += bytes;
                if (watch.ElapsedMilliseconds - lastUpdate >= 150 || done == total)
                {
                    double speed = done / 1e6 / Math.Max(watch.Elapsed.TotalSeconds, 0.000001);
                    progress.Report(new($"{(writing ? "Écriture" : "Lecture")} — {speed:N1} Mo/s", (writing ? 0 : 50) + 50.0 * done / total));
                    lastUpdate = watch.ElapsedMilliseconds;
                }
            }
            if (writing) file.Flush();
            return total / 1e6 / Math.Max(watch.Elapsed.TotalSeconds, 0.000001);
        }
        var write = Phase(true);
        var read = Phase(false);
        return new(write, read, mib);
    }
    public static LatencyResult Latency(string root, IProgress<TestProgress> progress, CancellationToken token)
    {
        var info = new DriveInfo(Path.GetPathRoot(root)!);
        RequireSpace(info, 16L * Chunk, $"Espace disponible insuffisant pour le test de latence : il faut 64 Mio plus une marge de {SafetyMargin(info.TotalSize) / (1024 * 1024)} Mio laissée libre.");
        using var file = new DirectFile(root);
        progress.Report(new("Préparation du test de latence…", 0));
        for (int i = 0; i < 16; i++) { token.ThrowIfCancellationRequested(); file.Transfer(Chunk, true); }
        file.Flush();
        double Phase(bool writing)
        {
            double ticks = 0;
            for (int i = 0; i < 400; i++)
            {
                token.ThrowIfCancellationRequested();
                file.Seek(Random.Shared.Next(16384) * 4096L);
                long start = Stopwatch.GetTimestamp();
                file.Transfer(4096, writing);
                ticks += Stopwatch.GetTimestamp() - start;
                if (i % 20 == 0) progress.Report(new($"Latence — {(writing ? "écritures" : "lectures")} aléatoires…", (writing ? 0 : 50) + i / 8.0));
            }
            return ticks * 1000 / Stopwatch.Frequency / 400;
        }
        return new(Phase(true), Phase(false));
    }
    // One exclusive handle for both phases. Windows deletes only this newly-created
    // temporary file when the handle closes, including cancellation and process termination.
    sealed class DirectFile : IDisposable
    {
        readonly SafeFileHandle handle;
        readonly IntPtr allocation;
        public DirectFile(string root)
        {
            if (!GetDiskFreeSpace(Path.GetPathRoot(root)!, out _, out uint sector, out _, out _)) throw Error();
            if (sector == 0 || sector > 4096 || 4096 % sector != 0) throw new IOException("Taille de secteur incompatible avec les accès de 4 Kio.");
            allocation = VirtualAlloc(IntPtr.Zero, (nuint)Chunk, 0x3000, 0x04);
            if (allocation == IntPtr.Zero) throw Error();
            try
            {
                var random = RandomNumberGenerator.GetBytes(Chunk);
                Marshal.Copy(random, 0, allocation, Chunk);
                // READ|WRITE|DELETE, CREATE_NEW, NO_BUFFERING|WRITE_THROUGH|DELETE_ON_CLOSE.
                handle = CreateFile(Path.Combine(root, ".technusb_" + Guid.NewGuid().ToString("N") + ".tmp"), 0xC0010000, 0, IntPtr.Zero, 1, 0xA4000100, IntPtr.Zero);
                if (handle.IsInvalid) { handle.Dispose(); throw Error(); }
            }
            catch { VirtualFree(allocation, 0, 0x8000); throw; }
        }
        public void Seek(long position) { if (!SetFilePointerEx(handle, position, out _, 0)) throw Error(); }
        public void Transfer(int count, bool writing)
        {
            uint transferred;
            bool ok = writing ? WriteFile(handle, allocation, (uint)count, out transferred, IntPtr.Zero) : ReadFile(handle, allocation, (uint)count, out transferred, IntPtr.Zero);
            if (!ok) throw Error();
            if (transferred != count) throw new IOException("Transfert incomplet : le disque a peut-être été débranché.");
        }
        public void Flush() { if (!FlushFileBuffers(handle)) throw Error(); }
        bool disposed;
        public void Dispose()
        {
            if (disposed) return; // never release the same memory twice
            disposed = true;
            handle.Dispose();
            VirtualFree(allocation, 0, 0x8000);
        }
    }
    static Win32Exception Error() => new(Marshal.GetLastWin32Error());
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, uint count, out uint read, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, uint count, out uint written, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetFilePointerEx(SafeFileHandle file, long position, out long next, uint method);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool FlushFileBuffers(SafeFileHandle file);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAlloc(IntPtr address, nuint size, uint type, uint protection);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualFree(IntPtr address, nuint size, uint type);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpace(string root, out uint sectors, out uint bytes, out uint free, out uint total);
}
