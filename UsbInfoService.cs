using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TechnUSB;
// Read-only hub queries. Match the storage device's PnP ancestors to a port's
// driver key; do not infer negotiated speed from a product name or USB version.
public static class UsbInfoService
{
    static readonly Guid HubInterface = new("f18a0e88-c30c-11d0-8815-00a0c906bed8");
    public static (string Description, double MaxMBps) Decode(byte speed, uint flags) =>
        (flags & 4) != 0 ? ("USB SuperSpeedPlus (10 Gbit/s ou plus)", 1000) :
        (flags & 1) != 0 || speed == 3 ? ("USB SuperSpeed (5 Gbit/s)", 500) : speed switch
        {
            0 => ("USB Low Speed (1,5 Mbit/s)", 0.1875),
            1 => ("USB Full Speed (12 Mbit/s)", 1.5),
            2 => ("USB High Speed (480 Mbit/s)", 60),
            _ => ("Non disponible", 0)
        };
    public static void Enrich(DiskVolume disk)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (CM_Locate_DevNode(out uint node, disk.PnpId, 0) != 0) return;
        for (int i = 0; i < 12; i++)
        {
            var id = new StringBuilder(1024);
            if (CM_Get_Device_ID(node, id, id.Capacity, 0) == 0 && IsUsbDeviceNode(id.ToString()))
            {
                byte[] key = new byte[2048]; uint length = (uint)key.Length;
                if (CM_Get_DevNode_Registry_Property(node, 0xA, out _, key, ref length, 0) == 0)
                    keys.Add(Encoding.Unicode.GetString(key, 0, (int)length).TrimEnd('\0'));
                // Stop at the USB device itself: its parent hub may run faster.
                break;
            }
            if (CM_Get_Parent(out uint parent, node, 0) != 0) break;
            node = parent;
        }
        if (keys.Count == 0) return;
        var guid = HubInterface;
        if (CM_Get_Device_Interface_List_Size(out uint chars, ref guid, null, 0) != 0 || chars < 2 || chars > 1_000_000) return;
        var paths = new char[chars];
        if (CM_Get_Device_Interface_List(ref guid, null, paths, chars, 0) != 0) return;
        foreach (string path in new string(paths).Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            using var hub = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (hub.IsInvalid) continue;
            byte[] info = new byte[76];
            if (!Query(hub, 258, info)) continue;
            int ports = info[6]; // USB_NODE_INFORMATION, packed USB_HUB_DESCRIPTOR.bNumberOfPorts.
            for (int port = 1; port <= ports; port++)
            {
                byte[] key = new byte[4096]; Set(key, 0, port);
                if (!Query(hub, 264, key)) continue;
                int length = BitConverter.ToInt32(key, 4);
                if (length < 10 || length > key.Length) continue;
                string driverKey = Encoding.Unicode.GetString(key, 8, length - 8).TrimEnd('\0');
                if (!keys.Contains(driverKey)) continue;
                byte[] connection = new byte[35]; Set(connection, 0, port);
                if (!Query(hub, 274, connection) || BitConverter.ToInt32(connection, 31) != 1) return;
                byte[] v2 = new byte[16]; Set(v2, 0, port); Set(v2, 4, 16); Set(v2, 8, 4);
                uint flags = Query(hub, 279, v2) ? BitConverter.ToUInt32(v2, 12) : 0;
                (disk.UsbSpeed, disk.UsbMaxMBps) = Decode(connection[23], flags);
                disk.UsbId = $"VID_{BitConverter.ToUInt16(connection, 12):X4} PID_{BitConverter.ToUInt16(connection, 14):X4}";
                return;
            }
        }
    }
    public static bool IsUsbDeviceNode(string id) => id.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase) && !id.Contains("&MI_", StringComparison.OrdinalIgnoreCase);
    static void Set(byte[] buffer, int offset, int value) => BitConverter.GetBytes(value).CopyTo(buffer, offset);
    static bool Query(SafeFileHandle hub, uint function, byte[] buffer) => DeviceIoControl(hub, (0x22u << 16) | (function << 2), buffer, buffer.Length, buffer, buffer.Length, out _, IntPtr.Zero);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern uint CM_Locate_DevNode(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll")] static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern uint CM_Get_Device_ID(uint node, StringBuilder id, int length, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern uint CM_Get_DevNode_Registry_Property(uint node, uint property, out uint type, byte[] buffer, ref uint length, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern uint CM_Get_Device_Interface_List_Size(out uint length, ref Guid guid, string? device, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern uint CM_Get_Device_Interface_List(ref Guid guid, string? device, [Out] char[] buffer, uint length, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle device, uint code, [In] byte[] input, int inputLength, [Out] byte[] output, int outputLength, out uint returned, IntPtr overlapped);
}
