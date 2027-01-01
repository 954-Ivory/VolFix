using NAudio.CoreAudioApi;
using VolFix.Core;
using Windows.Win32;

namespace VolFix.Audio;

internal static class DeviceCatalog
{
    private static readonly PropertyKey ContainerId = new(
        PInvoke.PKEY_Devices_ContainerId.fmtid, (int)PInvoke.PKEY_Devices_ContainerId.pid);

    public static string? DefaultId(MMDeviceEnumerator audio)
    {
        if (!audio.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device))
            return null;
        using (device) return device.ID;
    }

    public static AudioDevice[] Read(MMDeviceEnumerator audio)
    {
        var pairings = BluetoothInventory.ReadClassic();
        PairedDevice[]? classicContainers = null;
        PairedDevice[]? lowEnergy = null;
        string? current = DefaultId(audio);
        var result = new List<AudioDevice>();
        using var endpoints = audio.EnumerateAudioEndPoints(DataFlow.Render,
            DeviceState.Active | DeviceState.Unplugged | DeviceState.Disabled);
        foreach (var device in endpoints)
        {
            using (device)
            {
                var props = device.Properties;
                if (!props.TryGetValue<string>(PropertyKeys.PKEY_Device_ControllerDeviceId, out var path))
                    continue;
                props.TryGetValue<Guid>(ContainerId, out var container);
                string id = device.ID;
                string? key = AudioDevice.Identify(path, container, id);
                if (key is null) continue;
                IEnumerable<PairedDevice> candidates = pairings;
                if (path.Contains(@"BTHLEAUDIO\", StringComparison.OrdinalIgnoreCase))
                {
                    candidates = lowEnergy ??= BluetoothInventory.ReadByContainer(lowEnergy: true);
                }
                else if (container != Guid.Empty && AudioDevice.AddressFromController(path) is null)
                {
                    candidates = classicContainers ??= BluetoothInventory.ReadByContainer(lowEnergy: false);
                }
                var pairing = AudioDevice.FindPairing(candidates, path, container);
                if (pairing is null) continue;
                string name = string.IsNullOrWhiteSpace(pairing.Name) ? device.DeviceFriendlyName : pairing.Name;
                result.Add(new AudioDevice(key, id, name, device.State == DeviceState.Active, id == current));
            }
        }
        return AudioDevice.Merge(result);
    }
}
