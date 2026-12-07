namespace Cleaner.Core;

public sealed record NativeRemoval(int ExitCode, string Output);

public interface IDeviceBackend
{
    IReadOnlyList<DeviceInfo> GetSnapshot();
    Task<NativeRemoval> RemoveAsync(string instanceId);
}

public sealed record AuditEntry(DateTimeOffset Time, string Action, string InstanceId, string Message,
    DeviceInfo? Device = null, int? ExitCode = null);

public interface IAuditLog
{
    // Must durably write, or throw. A failed pre-removal log blocks removal.
    void Write(AuditEntry entry);
}

public enum RemovalStatus { Removed, Skipped, Failed, RestartRequired }

public sealed record RemovalResult(string InstanceId, string Name, RemovalStatus Status, string Message);

public sealed class CleanupService(IDeviceBackend backend, IAuditLog audit, CleanupScope scope = CleanupScope.UsbOnly)
{
    public async Task<IReadOnlyList<RemovalResult>> RemoveSelectedAsync(IEnumerable<DeviceInfo> selection,
        IProgress<RemovalResult>? progress = null)
    {
        var results = new List<RemovalResult>();
        foreach (var requested in CleanupPlan.OrderChildrenFirst(selection))
        {
            // A fresh, complete snapshot is mandatory for EACH selected device.
            // In particular, never infer absence from a failed lookup or enumeration.
            var snapshot = await Task.Run(backend.GetSnapshot);
            var current = snapshot.FirstOrDefault(d => string.Equals(d.InstanceId, requested.InstanceId,
                StringComparison.OrdinalIgnoreCase));
            var eligibility = current is null
                ? new Eligibility(false, L.T("RecordAlreadyAbsent"))
                : DevicePolicy.CheckForRemoval(current, snapshot, scope);

            RemovalResult result;
            if (!eligibility.Allowed)
            {
                result = new(requested.InstanceId, requested.Name, RemovalStatus.Skipped, eligibility.Reason);
                audit.Write(new(DateTimeOffset.Now, "skipped", requested.InstanceId, result.Message, current));
            }
            else
            {
                // No OS mutation is allowed before this succeeds.
                audit.Write(new(DateTimeOffset.Now, "before-removal", requested.InstanceId,
                    eligibility.Reason, current));
                var native = await backend.RemoveAsync(requested.InstanceId);
                // Do not infer success solely from localized PnPUtil output or an exit code.
                var after = await Task.Run(backend.GetSnapshot);
                bool remains = after.Any(d => string.Equals(d.InstanceId, requested.InstanceId,
                    StringComparison.OrdinalIgnoreCase));
                var status = native.ExitCode == 3010 ? RemovalStatus.RestartRequired
                    : native.ExitCode == 0 && !remains ? RemovalStatus.Removed : RemovalStatus.Failed;
                var message = status switch
                {
                    RemovalStatus.Removed => L.T("RecordRemoved"),
                    RemovalStatus.RestartRequired => L.T("RestartMessage"),
                    _ => L.T("NativeRemovalFailed", native.ExitCode, native.Output.Trim())
                };
                result = new(requested.InstanceId, requested.Name, status, message);
                audit.Write(new(DateTimeOffset.Now, "after-removal", requested.InstanceId,
                    message + Environment.NewLine + native.Output, current, native.ExitCode));
            }
            results.Add(result);
            progress?.Report(result);
        }
        return results;
    }
}
