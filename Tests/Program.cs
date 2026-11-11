using TechnUSB;

int passed = 0;
void Check(bool ok, string description) { if (!ok) throw new Exception("FAIL: " + description); Console.WriteLine("PASS: " + description); passed++; }
void Reject(Action action, string description)
{
    bool rejected = false;
    try { action(); } catch (Exception e) when (e is ArgumentException or InvalidOperationException or OperationCanceledException) { rejected = true; }
    Check(rejected, description);
}
DiskVolume External() => new() { External = true, Bus = "USB", DiskNumber = 7, DiskId = "test-only", DiskSize = 16L * 1024 * 1024 * 1024 };
Reject(() => StorageService.ValidateFormat(new DiskVolume(), "exFAT", "TEST"), "internal/unknown disk refused");
var boot = External(); boot.Protected = true;
Reject(() => StorageService.ValidateFormat(boot, "NTFS", "TEST"), "external boot disk refused");
var ro = External(); ro.ReadOnly = true;
Reject(() => StorageService.ValidateFormat(ro, "exFAT", "TEST"), "read-only disk refused");
var noId = External(); noId.DiskId = "";
Reject(() => StorageService.ValidateFormat(noId, "exFAT", "TEST"), "missing identity refused");
Reject(() => StorageService.ValidateFormat(External(), "APFS", "TEST"), "unsupported filesystem refused");
Reject(() => StorageService.ValidateFormat(External(), "FAT32", "TOO-LONG-NAME"), "FAT32 label limit enforced");
Reject(() => StorageService.ValidateFormat(External(), "exFAT", "bad/name"), "invalid label refused");
var large = External(); large.DiskSize = 64L * 1024 * 1024 * 1024;
Reject(() => StorageService.ValidateFormat(large, "FAT32", "TEST"), "large FAT32 disk refused before erase");
StorageService.ValidateFormat(External(), "exFAT", "TEST");
Check(true, "valid external format request accepted without executing format");
Check(UsbInfoService.Decode(2, 2).MaxMBps == 60, "capability does not override negotiated USB2 speed");
Check(UsbInfoService.Decode(2, 1).MaxMBps == 500, "USB3 operating flag decoded");
Check(UsbInfoService.Decode(2, 5).MaxMBps == 1000, "SuperSpeedPlus operating flag decoded");
Check(UsbInfoService.IsUsbDeviceNode(@"USB\VID_1234&PID_5678\ABC") && !UsbInfoService.IsUsbDeviceNode(@"USB\VID_1234&PID_5678&MI_00\ABC") && !UsbInfoService.IsUsbDeviceNode(@"USB\ROOT_HUB30\ABC"), "match physical USB device rather than interface or upstream hub");
var inventory = await StorageService.EnumerateAsync();
Check(inventory.Count > 0, "real Windows storage inventory");
Check(inventory.Where(x => x.Protected).All(x => !x.CanFormat), "all real protected disks reject format");
string dir = Path.Combine(Path.GetTempPath(), "TechnUSB-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
try
{
    var progress = new InlineProgress(_ => { });
    var speed = BenchmarkService.Speed(dir, 8, progress, CancellationToken.None);
    Check(speed.Write > 0 && speed.Read > 0, "real unbuffered write/read test on 8 MiB temporary file");
    Check(!Directory.EnumerateFiles(dir).Any(), "temporary benchmark file removed after success");
    var latency = BenchmarkService.Latency(dir, progress, CancellationToken.None);
    Check(latency.WriteMs > 0 && latency.ReadMs > 0, "real aligned random I/O latency test");
    Check(!Directory.EnumerateFiles(dir).Any(), "temporary latency file removed after success");
    using var cancel = new CancellationTokenSource();
    var cancelling = new InlineProgress(_ => cancel.Cancel());
    Reject(() => BenchmarkService.Speed(dir, 32, cancelling, cancel.Token), "active speed test cancellation");
    Check(!Directory.EnumerateFiles(dir).Any(), "temporary file removed on cancellation");
    using var cancelLatency = new CancellationTokenSource();
    Reject(() => BenchmarkService.Latency(dir, new InlineProgress(_ => cancelLatency.Cancel()), cancelLatency.Token), "latency preparation cancellation");
    Check(!Directory.EnumerateFiles(dir).Any(), "latency file removed on cancellation");
}
finally { Directory.Delete(dir); }
Console.WriteLine($"{passed} checks passed. No disk was formatted.");

sealed class InlineProgress(Action<TestProgress> action) : IProgress<TestProgress>
{ public void Report(TestProgress value) => action(value); }
