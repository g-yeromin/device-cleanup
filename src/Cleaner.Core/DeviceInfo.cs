namespace Cleaner.Core;

public sealed record DeviceInfo(
    string InstanceId,
    string Name,
    string ClassName,
    Guid ClassGuid,
    bool? IsPresent,
    uint? ProblemCode,
    uint? ConfigFlags,
    string? ParentId)
{
    // Missing dynamic ProblemCode is normal for some phantom devnodes. This must
    // only be set for an explicit "property/devnode not found" result, never for
    // an access error, malformed value or a generic failure.
    public bool ProblemCodeUnavailableForPhantom { get; init; }
    public string ReadDiagnostics { get; init; } = "";
    public Guid? BusTypeGuid { get; init; }
    public string? EnumeratorName { get; init; }
    public string[] LocationPaths { get; init; } = [];
}

public sealed record Eligibility(bool Allowed, string Reason);
public enum CleanupScope { UsbOnly, AllDisconnected }

public static class DevicePolicy
{
    private const uint ConfigFlagDisabled = 1;
    private const uint ProblemDisabled = 22;

    public static Eligibility Check(DeviceInfo device, IReadOnlyList<DeviceInfo> snapshot, CleanupScope scope = CleanupScope.UsbOnly) =>
        CheckTree(device, snapshot, scope, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    // At execution time children must already be gone, even if they were safe
    // at scan time. Never let a parent removal implicitly remove another record.
    public static Eligibility CheckForRemoval(DeviceInfo device, IReadOnlyList<DeviceInfo> snapshot, CleanupScope scope = CleanupScope.UsbOnly)
    {
        var state = CheckState(device, snapshot, scope);
        if (!state.Allowed) return state;
        return snapshot.Any(child => string.Equals(child.ParentId, device.InstanceId, StringComparison.OrdinalIgnoreCase))
            ? new(false, L.T("ReasonChildrenRemain")) : state;
    }

    private static Eligibility CheckTree(DeviceInfo device, IReadOnlyList<DeviceInfo> snapshot, CleanupScope scope, HashSet<string> path)
    {
        var state = CheckState(device, snapshot, scope);
        if (!state.Allowed) return state;
        if (!path.Add(device.InstanceId)) return new(false, L.T("ReasonCycle"));
        foreach (var child in snapshot.Where(d => string.Equals(d.ParentId, device.InstanceId, StringComparison.OrdinalIgnoreCase)))
        {
            var childState = CheckTree(child, snapshot, scope, path);
            if (!childState.Allowed)
                return new(false, L.T("ReasonChild", child.Name, childState.Reason));
        }
        path.Remove(device.InstanceId);
        return state;
    }

    private static Eligibility CheckState(DeviceInfo device, IReadOnlyList<DeviceInfo> snapshot, CleanupScope scope)
    {
        if (string.IsNullOrWhiteSpace(device.InstanceId))
            return new(false, L.T("ReasonMissingId"));
        if (device.IsPresent != false)
            return new(false, L.T("ReasonPresent"));
        if (device.ProblemCode == ProblemDisabled || (device.ConfigFlags.GetValueOrDefault() & ConfigFlagDisabled) != 0)
            return new(false, L.T("ReasonDisabled"));
        if (device.ConfigFlags is null)
            return new(false, L.T("ReasonUnknownFlags"));
        if (device.ProblemCode is null && !device.ProblemCodeUnavailableForPhantom)
            return new(false, L.T("ReasonUnknownProblem"));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { device.InstanceId };
        var current = device;
        while (!string.IsNullOrWhiteSpace(current.ParentId))
        {
            var parent = snapshot.FirstOrDefault(d => string.Equals(d.InstanceId, current.ParentId, StringComparison.OrdinalIgnoreCase));
            if (parent is null || !seen.Add(parent.InstanceId)) break;
            if (parent.ProblemCode == ProblemDisabled || (parent.ConfigFlags.GetValueOrDefault() & ConfigFlagDisabled) != 0)
                return new(false, L.T("ReasonAncestorDisabled"));
            current = parent;
        }
        var usb = UsbConnection.Check(device, snapshot);
        if (!usb.Confirmed && scope == CleanupScope.UsbOnly)
            return new(false, L.T("ReasonOtherScope"));
        return new(true, usb.Confirmed
            ? L.T("ReasonReadyUsb")
            : L.T("ReasonReadyOther"));
    }
}
