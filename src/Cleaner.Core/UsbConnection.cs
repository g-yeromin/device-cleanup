namespace Cleaner.Core;

public sealed record UsbEvidence(bool Confirmed, string Evidence);

public static class UsbConnection
{
    public static readonly Guid UsbBusType = new("9d7debbc-c85d-11d1-9eb4-006008c3a19a");
    public static readonly Guid PciBusType = new("c8ebdfb0-b510-11d0-80e5-00a0c92542e3");
    private static readonly HashSet<string> UsbEnumerators = new(StringComparer.OrdinalIgnoreCase)
        { "USB", "USBSTOR", "USBPRINT", "USBSCAN" };
    private static readonly HashSet<string> NonUsbEnumerators = new(StringComparer.OrdinalIgnoreCase)
        { "PCI", "ACPI", "IDE", "SATA", "NVME", "UEFI", "VMBUS", "SD", "SDBUS", "PCMCIA", "1394", "HDAUDIO", "INTELAUDIO", "HTREE", "ROOT" };

    public static UsbEvidence Check(DeviceInfo device, IReadOnlyList<DeviceInfo> snapshot)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var current = device;
        while (seen.Add(current.InstanceId))
        {
            string enumerator = current.InstanceId.Split('\\', 2)[0];
            // Explicit non-USB transports take precedence over a name, a distant
            // USB ancestor, or contradictory optional metadata (e.g. USB4 PCIe).
            if (NonUsbEnumerators.Contains(enumerator) ||
                NonUsbEnumerators.Contains(current.EnumeratorName ?? "") || current.BusTypeGuid == PciBusType)
                return new(false, L.T("UsbOtherBus"));

            string? evidence = UsbEnumerators.Contains(enumerator) ? L.T("UsbId", enumerator)
                : UsbEnumerators.Contains(current.EnumeratorName ?? "") ? L.T("UsbEnumerator", current.EnumeratorName)
                : current.BusTypeGuid == UsbBusType ? L.T("UsbBus")
                : IsEncodedUsbVolume(current.InstanceId) ? L.T("UsbVolume")
                : current.LocationPaths.Any(IsUsbLocationPath) ? L.T("UsbLocation")
                : null;
            if (evidence is not null)
                return new(true, current.InstanceId.Equals(device.InstanceId, StringComparison.OrdinalIgnoreCase)
                    ? evidence : L.T("UsbParent", current.InstanceId, evidence));
            if (string.IsNullOrWhiteSpace(current.ParentId)) break;
            var parent = snapshot.FirstOrDefault(d => string.Equals(d.InstanceId, current.ParentId, StringComparison.OrdinalIgnoreCase));
            if (parent is null) break;
            current = parent;
        }
        return new(false, L.T("UsbUnknown"));
    }

    private static bool IsEncodedUsbVolume(string id)
    {
        const string prefix = @"STORAGE\VOLUME\";
        return id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
            id[prefix.Length..].StartsWith("_??_USBSTOR#", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUsbLocationPath(string path)
    {
        // Use the nearest physical bus in the path. A PCI/SATA/NVMe hop after
        // an earlier USB segment must not turn a non-USB device into a USB one.
        foreach (string part in path.Split('#').Reverse())
        {
            if (part.StartsWith("PCI(", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("SATA(", StringComparison.OrdinalIgnoreCase) ||
                part.StartsWith("NVME(", StringComparison.OrdinalIgnoreCase)) return false;
            if (part.StartsWith("USB(", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
