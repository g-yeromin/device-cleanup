using Cleaner.Core;

var usb = new DeviceInfo(@"USB\VID_1234&PID_5678\OLD", "Старий USB-пристрій", "USB",
    new Guid("36fc9e60-c465-11cf-8056-444553540000"), false, 45, 0, @"ROOT\PARENT\0");
int passed = 0;

await Check("Only confirmed disconnected leaf devices are offered", () =>
{
    Assert(DevicePolicy.Check(usb, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { IsPresent = true }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { IsPresent = null }, [usb]).Allowed);
    Assert(DevicePolicy.Check(usb with { ProblemCode = 0 }, [usb]).Allowed);
    Assert(DevicePolicy.Check(usb with { ProblemCode = 10 }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { ProblemCode = null }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { ConfigFlags = null }, [usb]).Allowed);
    return Task.CompletedTask;
});

await Check("Problem codes decode from actual signed and unsigned 32-bit property values", () =>
{
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x7, [45, 0, 0, 0]) == 45);
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x6, [45, 0, 0, 0]) == 45);
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x6, [0, 0, 0, 0]) == 0);
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x6, [255, 255, 255, 255]) is null);
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x1007, [45, 0, 0, 0]) is null);
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x12, [45, 0, 0, 0]) is null);
    Assert(DevicePropertyDecoder.NonNegativeInt32(0x7, [45]) is null);
    return Task.CompletedTask;
});

await Check("Missing phantom-only ProblemCode is distinct from a generic read failure", () =>
{
    var phantom = usb with { ProblemCode = null, ProblemCodeUnavailableForPhantom = true };
    Assert(DevicePolicy.Check(phantom, [phantom]).Allowed);
    Assert(!DevicePolicy.Check(phantom with { ProblemCodeUnavailableForPhantom = false }, [phantom]).Allowed);
    Assert(!DevicePolicy.Check(phantom with { ConfigFlags = null }, [phantom]).Allowed);
    Assert(!DevicePolicy.Check(phantom with { ConfigFlags = 1 }, [phantom]).Allowed);
    Assert(!DevicePolicy.Check(phantom with { IsPresent = true }, [phantom]).Allowed);
    Assert(!DevicePolicy.Check(phantom with { IsPresent = null }, [phantom]).Allowed);
    return Task.CompletedTask;
});

await Check("213 confirmed disconnected records with ProblemCode zero are not all silently discarded", () =>
{
    var records = Enumerable.Range(1, 213).Select(i => usb with
    {
        InstanceId = $@"USB\VID_1B1C&PID_0A51\OLD_PORT_{i}",
        Name = "CORSAIR VOID ELITE Wireless Gaming Dongle", ProblemCode = 0
    }).ToArray();
    var report = ScanReport.Assess(records);
    Assert(report.Count == 213);
    Assert(report.All(a => a.Eligibility.Allowed));
    return Task.CompletedTask;
});

await Check("Headphones in different USB ports are distinguished by instance ID, not display name", async () =>
{
    var current = usb with { InstanceId = @"USB\HEADSET\CURRENT", Name = "CORSAIR VOID ELITE Wireless Gaming Dongle", IsPresent = true, ProblemCode = 0 };
    var old1 = current with { InstanceId = @"USB\HEADSET\OLD_PORT_1", IsPresent = false };
    var old2 = old1 with { InstanceId = @"USB\HEADSET\OLD_PORT_2" };
    var old3 = old1 with { InstanceId = @"USB\HEADSET\OLD_PORT_3" };
    DeviceInfo[] snapshot = [current, old1, old2, old3];
    var report = ScanReport.Assess(snapshot);
    Assert(report.Count == 3 && report.All(a => a.Eligibility.Allowed));
    Assert(report.All(a => a.Device.InstanceId != current.InstanceId));
    var backend = new FakeBackend(snapshot, [current, old2, old3]);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([old1]);
    Assert(result.Single().Status == RemovalStatus.Removed);
    Assert(backend.Removed.SequenceEqual([old1.InstanceId]));
});

await Check("Scan reports preserve blocked records and their reasons without making them removable", async () =>
{
    var disabled = usb with { InstanceId = "DISABLED", ConfigFlags = 1 };
    var system = usb with { InstanceId = "SYSTEM", ClassGuid = new("4d36e97d-e325-11ce-bfc1-08002be10318") };
    var unknown = usb with { InstanceId = "UNKNOWN", IsPresent = null };
    var present = usb with { InstanceId = "PRESENT", IsPresent = true };
    DeviceInfo[] snapshot = [usb, disabled, system, unknown, present];
    var report = ScanReport.Assess(snapshot);
    Assert(report.Count == 4);
    Assert(report.Count(a => a.Eligibility.Allowed) == 1);
    Assert(report.Where(a => !a.Eligibility.Allowed).All(a => !string.IsNullOrWhiteSpace(a.Eligibility.Reason)));
    var backend = new FakeBackend(snapshot);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([disabled]);
    Assert(result.Single().Status == RemovalStatus.Skipped);
    Assert(backend.Removed.Count == 0);
});

await Check("Manual disable is protected, including disconnected disabled devices", () =>
{
    Assert(!DevicePolicy.Check(usb with { ConfigFlags = 1 }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { ConfigFlags = 0x81 }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { ProblemCode = 22 }, [usb]).Allowed);
    return Task.CompletedTask;
});

await Check("Non-USB storage and core hardware require explicit manual mode", () =>
{
    Assert(!DevicePolicy.Check(usb with { InstanceId = @"SCSI\DISK\OLD", ClassGuid = new("4d36e967-e325-11ce-bfc1-08002be10318") }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { InstanceId = @"PCI\VEN_TEST\OLD", ClassGuid = new("4d36e97d-e325-11ce-bfc1-08002be10318") }, [usb]).Allowed);
    Assert(!DevicePolicy.Check(usb with { InstanceId = @"UNKNOWN\UNKNOWN\OLD", ClassGuid = Guid.Empty }, [usb]).Allowed);
    return Task.CompletedTask;
});

await Check("Parents of present or disabled children are never offered", () =>
{
    var child = usb with { InstanceId = "CHILD", ParentId = usb.InstanceId.ToLowerInvariant(), IsPresent = true };
    Assert(!DevicePolicy.Check(usb, [usb, child]).Allowed);
    Assert(!DevicePolicy.Check(usb, [usb, child with { IsPresent = false, ConfigFlags = 1 }]).Allowed);
    return Task.CompletedTask;
});

await Check("A device reconnected after scanning is skipped without invoking removal", async () =>
{
    var backend = new FakeBackend([usb with { IsPresent = true, ProblemCode = 0 }]);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.Skipped);
    Assert(backend.Removed.Count == 0);
});

await Check("A device disabled after scanning is skipped without invoking removal", async () =>
{
    var backend = new FakeBackend([usb with { ConfigFlags = 1 }]);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.Skipped);
    Assert(backend.Removed.Count == 0);
});

await Check("A disappeared record is skipped, never interpreted as an eligible device", async () =>
{
    var backend = new FakeBackend(Array.Empty<DeviceInfo>());
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.Skipped);
    Assert(backend.Removed.Count == 0);
});

await Check("Successful removal requires an absent post-removal record and journals both states", async () =>
{
    var backend = new FakeBackend([usb], []);
    var audit = new MemoryAudit();
    var result = await new CleanupService(backend, audit).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.Removed);
    Assert(backend.Removed.SequenceEqual([usb.InstanceId]));
    Assert(audit.Entries.Select(e => e.Action).SequenceEqual(["before-removal", "after-removal"]));
    Assert(audit.Entries[0].Device == usb);
});

await Check("Duplicate instance IDs are removed once, case-insensitively", async () =>
{
    var backend = new FakeBackend([usb], []);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb,
        usb with { InstanceId = usb.InstanceId.ToLowerInvariant() }]);
    Assert(result.Count == 1);
    Assert(backend.Removed.Count == 1);
});

await Check("Every selected device gets a fresh state check", async () =>
{
    var second = usb with { InstanceId = "SECOND" };
    var backend = new FakeBackend([usb, second], [second], [second with { IsPresent = true }]);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb, second]);
    Assert(result[0].Status == RemovalStatus.Removed);
    Assert(result[1].Status == RemovalStatus.Skipped);
    Assert(backend.Removed.SequenceEqual([usb.InstanceId]));
});

await Check("A successful exit code with a remaining record is reported as failure", async () =>
{
    var backend = new FakeBackend([usb], [usb]);
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.Failed);
});

await Check("A failed native exit code is never reported as successful", async () =>
{
    var backend = new FakeBackend([usb], []) { ExitCode = 5 };
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.Failed);
});

await Check("Restart-required is reported separately from successful removal", async () =>
{
    var backend = new FakeBackend([usb], [usb]) { ExitCode = 3010 };
    var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]);
    Assert(result.Single().Status == RemovalStatus.RestartRequired);
});

await Check("Failure to write the pre-removal audit blocks removal", async () =>
{
    var backend = new FakeBackend([usb]);
    await AssertThrows<IOException>(() => new CleanupService(backend, new FailingAudit()).RemoveSelectedAsync([usb]));
    Assert(backend.Removed.Count == 0);
});

await Check("An incomplete scan aborts instead of interpreting missing devices as absent", async () =>
{
    var backend = new FakeBackend();
    await AssertThrows<InvalidOperationException>(() => new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb]));
    Assert(backend.Removed.Count == 0);
});

await Check("Failed post-removal verification stops before touching the next device", async () =>
{
    var second = usb with { InstanceId = "SECOND" };
    var backend = new FakeBackend([usb, second]);
    await AssertThrows<InvalidOperationException>(() => new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([usb, second]));
    Assert(backend.Removed.SequenceEqual([usb.InstanceId]));
});

await UsbCleanupScenarios.Run(Check, usb);
await LocalizationScenarios.Run(Check, usb);
await UpdateScenarios.Run(Check);
await Check("Portable settings and logs resolve under the executable directory, not the user profile", () =>
{
    string app = Path.Combine(Path.GetTempPath(), "Device Cleanup Portable");
    string profile = Path.Combine(Path.GetTempPath(), "Unrelated Profile");
    var portable = StorageLayout.Create(app, profile, portable: true);
    Assert(portable.IsPortable);
    Assert(portable.SettingsFile == Path.Combine(Path.GetFullPath(app), "Data", "settings.json"));
    Assert(portable.LogDirectory == Path.Combine(Path.GetFullPath(app), "Data", "Logs"));
    Assert(!portable.DataDirectory.StartsWith(Path.GetFullPath(profile), StringComparison.Ordinal));
    return Task.CompletedTask;
});
await Check("Installed builds preserve the previous per-user settings and log location", () =>
{
    string profile = Path.Combine(Path.GetTempPath(), "Device Cleanup Profile");
    var installed = StorageLayout.Create(Path.Combine(Path.GetTempPath(), "Program Files", "DeviceCleanup"), profile, portable: false);
    Assert(!installed.IsPortable);
    Assert(installed.SettingsFile == Path.Combine(Path.GetFullPath(profile), "UnpluggedDeviceCleaner", "settings.json"));
    Assert(installed.LogDirectory == Path.Combine(Path.GetFullPath(profile), "UnpluggedDeviceCleaner", "Logs"));
    return Task.CompletedTask;
});
await Check("Resolving portable paths with spaces and Unicode creates no directories or profile files", () =>
{
    string app = Path.Combine(Path.GetTempPath(), "Device Cleanup test " + Guid.NewGuid().ToString("N"), "Портативна програма");
    var layout = StorageLayout.Create(app, Path.Combine(app, "unused-profile"), portable: true);
    Assert(Path.IsPathFullyQualified(layout.DataDirectory));
    Assert(!Directory.Exists(app));
    return Task.CompletedTask;
});
Console.WriteLine($"PASS: {passed} safety scenarios. Windows native integration must be checked on Windows 11.");
return;

async Task Check(string name, Func<Task> test)
{
    try { await test(); passed++; Console.WriteLine("PASS: " + name); }
    catch (Exception ex) { Console.Error.WriteLine("FAIL: " + name + ": " + ex); Environment.Exit(1); }
}

static void Assert(bool condition)
{
    if (!condition) throw new InvalidOperationException("Assertion failed.");
}

static async Task AssertThrows<T>(Func<Task> operation) where T : Exception
{
    try { await operation(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected exception: " + typeof(T).Name);
}

sealed class FakeBackend(params DeviceInfo[][] snapshots) : IDeviceBackend
{
    private readonly Queue<DeviceInfo[]> _snapshots = new(snapshots);
    public List<string> Removed { get; } = [];
    public int ExitCode { get; init; }
    public IReadOnlyList<DeviceInfo> GetSnapshot() => _snapshots.Count > 0
        ? _snapshots.Dequeue() : throw new InvalidOperationException("Enumeration failed.");
    public Task<NativeRemoval> RemoveAsync(string id)
    {
        Removed.Add(id);
        return Task.FromResult(new NativeRemoval(ExitCode, "Fake native output"));
    }
}

sealed class MemoryAudit : IAuditLog
{
    public List<AuditEntry> Entries { get; } = [];
    public void Write(AuditEntry entry) => Entries.Add(entry);
}

sealed class FailingAudit : IAuditLog
{
    public void Write(AuditEntry entry) => throw new IOException("Audit disk is full.");
}
