namespace Cleaner.Core;

public sealed record CleanupPlan(IReadOnlyList<DeviceInfo> Devices, int AddedChildren)
{
    public static CleanupPlan Create(IEnumerable<DeviceInfo> selection, IReadOnlyList<DeviceInfo> snapshot, CleanupScope scope = CleanupScope.UsbOnly)
    {
        var selected = selection.DistinctBy(d => d.InstanceId, StringComparer.OrdinalIgnoreCase).ToList();
        var expanded = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<DeviceInfo>(selected);
        while (queue.TryDequeue(out var requested))
        {
            if (expanded.ContainsKey(requested.InstanceId)) continue;
            var device = snapshot.FirstOrDefault(d => string.Equals(d.InstanceId, requested.InstanceId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException(L.T("SnapshotMissing"));
            var eligibility = DevicePolicy.Check(device, snapshot, scope);
            if (!eligibility.Allowed) throw new InvalidOperationException($"{device.Name}: {eligibility.Reason}");
            expanded.Add(device.InstanceId, device);
            foreach (var child in snapshot.Where(d => string.Equals(d.ParentId, device.InstanceId, StringComparison.OrdinalIgnoreCase)))
                queue.Enqueue(child);
        }
        return new(OrderChildrenFirst(expanded.Values), expanded.Count - selected.Count);
    }

    public static IReadOnlyList<DeviceInfo> OrderChildrenFirst(IEnumerable<DeviceInfo> devices)
    {
        var unique = devices.DistinctBy(d => d.InstanceId, StringComparer.OrdinalIgnoreCase).ToList();
        var children = unique.Where(d => !string.IsNullOrWhiteSpace(d.ParentId))
            .ToLookup(d => d.ParentId!, StringComparer.OrdinalIgnoreCase);
        var completed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var path = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<DeviceInfo>();
        void Visit(DeviceInfo device)
        {
            if (completed.Contains(device.InstanceId)) return;
            if (!path.Add(device.InstanceId)) throw new InvalidOperationException(L.T("ReasonCycle"));
            foreach (var child in children[device.InstanceId]) Visit(child);
            path.Remove(device.InstanceId);
            completed.Add(device.InstanceId);
            ordered.Add(device);
        }
        foreach (var device in unique) Visit(device);
        return ordered;
    }
}
