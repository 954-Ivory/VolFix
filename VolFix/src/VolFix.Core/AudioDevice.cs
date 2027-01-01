namespace VolFix.Core;

public sealed record PairedDevice(string? Address, Guid Container, string Name);

public sealed record AudioDevice(string Key, string EndpointId, string Name, bool Connected, bool IsDefault)
{
    public static PairedDevice? FindPairing(IEnumerable<PairedDevice> devices, string controller, Guid container)
    {
        if (container != Guid.Empty && devices.FirstOrDefault(p => p.Container == container) is { } match)
            return match;
        var address = AddressFromController(controller);
        return address == null ? null :
            devices.FirstOrDefault(p => address.Equals(p.Address, StringComparison.OrdinalIgnoreCase));
    }

    // Container IDs survive endpoint recreation. Use the Bluetooth address as a
    // secondary identity on drivers that do not expose a container.
    public static string? Identify(string? controller, Guid container, string endpointId)
    {
        if (controller is null) return null;
        bool classic = controller.Contains(@"BTHENUM\{0000110B-", StringComparison.OrdinalIgnoreCase);
        bool le = controller.Contains(@"BTHLEAUDIO\", StringComparison.OrdinalIgnoreCase);
        if (!classic && !le) return null;
        if (container != Guid.Empty) return $"device:{container:D}";
        return AddressFromController(controller) is { } address ? "bt:" + address : "endpoint:" + endpointId;
    }

    public static string? AddressFromController(string controller)
    {
        int index = controller.LastIndexOf('&') + 1;
        if (index > 0 && controller.Length >= index + 12)
        {
            string address = controller.Substring(index, 12);
            if (address.All(Uri.IsHexDigit) && address != "000000000000")
                return address.ToUpperInvariant();
        }
        return null;
    }

    public static AudioDevice[] Merge(IEnumerable<AudioDevice> endpoints) =>
        endpoints.OrderByDescending(x => x.IsDefault).ThenByDescending(x => x.Connected)
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .DistinctBy(x => x.Key, StringComparer.OrdinalIgnoreCase).ToArray();
}

public sealed record Preferences
{
    public bool Enabled { get; init; } = true;
    public string[] Devices { get; init; } = [];
    public int ResumeDelayMs { get; init; } = 500;
    public string Language { get; init; } = "system";
    public bool Includes(string key) => Devices.Contains(key, StringComparer.OrdinalIgnoreCase);
    public bool ShouldRepair(AudioDevice? device) =>
        Enabled && device is { Connected: true, IsDefault: true } && Includes(device.Key);

    public Preferences WithDevice(string key, bool enabled)
    {
        if (Includes(key) == enabled) return this;
        return this with
        {
            Devices = enabled ? [.. Devices, key] : Devices
                .Where(item => !item.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray()
        };
    }
}
