namespace Cleaner.Core;

public sealed record DeviceAssessment(DeviceInfo Device, Eligibility Eligibility)
{
    public UsbEvidence Usb { get; init; } = new(false, L.T("UsbUnchecked"));
}

public static class ScanReport
{
    // Include unknown presence in diagnostics, but never offer it for removal.
    public static IReadOnlyList<DeviceAssessment> Assess(IReadOnlyList<DeviceInfo> snapshot, CleanupScope scope = CleanupScope.UsbOnly) => snapshot
        .Where(d => d.IsPresent != true)
        .Select(d => new DeviceAssessment(d, DevicePolicy.Check(d, snapshot, scope)) { Usb = UsbConnection.Check(d, snapshot) })
        .OrderByDescending(a => a.Eligibility.Allowed)
        .ThenByDescending(a => a.Usb.Confirmed)
        .ThenBy(a => a.Device.ClassName)
        .ThenBy(a => a.Device.Name)
        .ToList();
}
