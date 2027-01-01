using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using VolFix.Core;
using VolFix.Storage;

namespace VolFix.Audio;

/// <summary>Enumerates Windows pairings only. No discovery or connection attempts.</summary>
internal static class BluetoothInventory
{
    private const int NoMoreItems = 259;
    private const int NotFound = 1168;
    private const int ServiceNotActive = 1062;
    private static bool reportedQueryFailure;

    public static List<PairedDevice> ReadClassic()
    {
        var result = new List<PairedDevice>();
        var query = new SearchParameters
        {
            Size = Marshal.SizeOf<SearchParameters>(),
            ReturnAuthenticated = 1,
            ReturnRemembered = 1
        };
        var info = new DeviceInfo { Size = Marshal.SizeOf<DeviceInfo>() };
        var handle = BluetoothFindFirstDevice(ref query, ref info);
        if (handle == 0)
        {
            int error = Marshal.GetLastWin32Error();
            if (error is NoMoreItems or NotFound or ServiceNotActive) return result;
            throw new Win32Exception(error);
        }
        try
        {
            do
            {
                if (info.Authenticated != 0 || info.Remembered != 0)
                    result.Add(new PairedDevice(info.Address.ToString("X12"), Guid.Empty, info.Name));
            } while (BluetoothFindNextDevice(handle, ref info));

            int error = Marshal.GetLastWin32Error();
            if (error != NoMoreItems) throw new Win32Exception(error);
        }
        finally { BluetoothFindDeviceClose(handle); }
        return result;
    }

    // LE and classic drivers without an address in the controller path need container IDs.
    public static PairedDevice[] ReadByContainer(bool lowEnergy)
    {
        try
        {
            var result = ReadAssociationsAsync(lowEnergy).WaitAsync(TimeSpan.FromSeconds(2))
                .GetAwaiter().GetResult();
            reportedQueryFailure = false;
            return result;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or TimeoutException or COMException)
        {
            if (!reportedQueryFailure) LocalData.Log($"Bluetooth container lookup failed · {ex.Message}");
            reportedQueryFailure = true;
            return [];
        }
    }

    private static async Task<PairedDevice[]> ReadAssociationsAsync(bool lowEnergy)
    {
        const string container = "System.Devices.Aep.ContainerId";
        const string address = "System.Devices.Aep.DeviceAddress";
        string selector = lowEnergy ? BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)
            : BluetoothDevice.GetDeviceSelectorFromPairingState(true);
        var devices = await DeviceInformation.FindAllAsync(selector,
            [container, address], DeviceInformationKind.AssociationEndpoint);
        return devices.Select(device => new PairedDevice(
            device.Properties.GetValueOrDefault(address) is string value ? value.Replace(":", "") : null,
            device.Properties.GetValueOrDefault(container) is Guid id ? id : Guid.Empty,
            device.Name)).ToArray();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SearchParameters
    {
        public int Size, ReturnAuthenticated, ReturnRemembered, ReturnUnknown, ReturnConnected, IssueInquiry;
        public byte TimeoutMultiplier;
        public nint Radio;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime
    {
        public ushort Year, Month, DayOfWeek, Day, Hour, Minute, Second, Milliseconds;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DeviceInfo
    {
        public int Size;
        public ulong Address;
        public int ClassOfDevice, Connected, Remembered, Authenticated;
        public SystemTime LastSeen, LastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string Name;
    }

    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern nint BluetoothFindFirstDevice(ref SearchParameters query, ref DeviceInfo info);
    [DllImport("bthprops.cpl", SetLastError = true)]
    private static extern bool BluetoothFindNextDevice(nint handle, ref DeviceInfo info);
    [DllImport("bthprops.cpl")]
    private static extern bool BluetoothFindDeviceClose(nint handle);
}
