using Cleaner.Core;

internal static class UsbCleanupScenarios
{
    public static async Task Run(Func<string, Func<Task>, Task> check, DeviceInfo usb)
    {
        var disk = usb with
        {
            InstanceId = @"USBSTOR\DISK&VEN_KINGSTON&PROD_DATATRAVELER\ANONYMOUS&0",
            ClassName = "DiskDrive", ClassGuid = new("4d36e967-e325-11ce-bfc1-08002be10318"),
            ProblemCode = null, ProblemCodeUnavailableForPhantom = true
        };

        await check("USB flash disks and unclassified USB receiver entries are no longer blocked by class", () =>
        {
            Assert(DevicePolicy.Check(disk, [disk]).Allowed);
            var receiver = usb with { ClassName = "Unknown", ClassGuid = Guid.Empty };
            Assert(DevicePolicy.Check(receiver, [receiver]).Allowed);
            return Task.CompletedTask;
        });

        await check("Names and class labels never promote SATA, PCI, NVMe or unknown transports to USB", () =>
        {
            foreach (string id in new[] { @"PCI\VEN_TEST\OLD", @"ACPI\TEST\OLD", @"IDE\DISK\OLD",
                         @"SATA\DISK\OLD", @"NVME\DISK\OLD", @"SCSI\DISK\OLD", @"ROOT\LEGACY\OLD" })
            {
                var other = usb with { InstanceId = id, Name = "USB Flash Disk", ClassName = "USB" };
                Assert(!UsbConnection.Check(other, [other]).Confirmed);
                Assert(!DevicePolicy.Check(other, [other]).Allowed);
                Assert(DevicePolicy.Check(other, [other], CleanupScope.AllDisconnected).Allowed);
            }
            return Task.CompletedTask;
        });

        await check("Manual mode keeps presence, disable and unreadable-state protections", () =>
        {
            var other = disk with { InstanceId = @"SCSI\DISK\REPLACED" };
            foreach (var blocked in new[] { other with { IsPresent = true }, other with { IsPresent = null },
                         other with { ConfigFlags = 1 }, other with { ProblemCode = 22 }, other with { ConfigFlags = null },
                         other with { ProblemCode = null, ProblemCodeUnavailableForPhantom = false } })
                Assert(!DevicePolicy.Check(blocked, [blocked], CleanupScope.AllDisconnected).Allowed);
            return Task.CompletedTask;
        });

        var adapter = usb with { InstanceId = @"USB\VID_TEST&PID_UASP\OLD", ClassName = "SCSIAdapter" };
        var uasDisk = disk with { InstanceId = @"SCSI\DISK&VEN_TEST\OLD", ParentId = adapter.InstanceId };
        var volume = disk with { InstanceId = @"STORAGE\VOLUME\ANONYMOUS", ClassName = "Volume",
            ClassGuid = new("71a27cdd-812a-11d0-bec7-08002be2092f"), ParentId = uasDisk.InstanceId };
        DeviceInfo[] tree = [adapter, uasDisk, volume];

        await check("UASP SCSI disks and their volumes inherit USB provenance from an actual USB ancestor", () =>
        {
            Assert(UsbConnection.Check(uasDisk, tree).Confirmed);
            Assert(UsbConnection.Check(volume, tree).Confirmed);
            Assert(tree.All(d => DevicePolicy.Check(d, tree).Allowed));
            return Task.CompletedTask;
        });

        await check("An encoded USBSTOR volume remains identifiable when its old parent metadata is missing", () =>
        {
            var oldVolume = volume with { ParentId = null, InstanceId = @"STORAGE\VOLUME\_??_USBSTOR#DISK&VEN_TEST#ANON&0#{GUID}" };
            Assert(UsbConnection.Check(oldVolume, [oldVolume]).Confirmed);
            var unrelated = oldVolume with { InstanceId = @"STORAGE\VOLUME\_??_SCSI#DISK&PROD_USB#ANON&0#{GUID}" };
            Assert(!UsbConnection.Check(unrelated, [unrelated]).Confirmed);
            return Task.CompletedTask;
        });

        await check("USB bus GUID and nearest USB location paths are recognized without trusting a PCI tunnel", () =>
        {
            var unknown = disk with { InstanceId = @"SCSI\DISK\ANON", ParentId = null, BusTypeGuid = UsbConnection.UsbBusType };
            Assert(UsbConnection.Check(unknown, [unknown]).Confirmed);
            var located = unknown with { BusTypeGuid = null, LocationPaths = ["PCIROOT(0)#PCI(1400)#USBROOT(0)#USB(3)#SCSI(0)"] };
            Assert(UsbConnection.Check(located, [located]).Confirmed);
            Assert(!UsbConnection.Check(located with { LocationPaths = ["PCIROOT(0)#USB(3)#PCI(1)#SCSI(0)"] }, [located]).Confirmed);
            Assert(!UsbConnection.Check(unknown with { BusTypeGuid = UsbConnection.PciBusType }, [unknown]).Confirmed);
            Assert(!UsbConnection.Check(unknown with { InstanceId = @"PCI\VEN_TEST\ANON" }, [unknown]).Confirmed);
            return Task.CompletedTask;
        });

        await check("Missing parents and cycles do not create USB evidence", () =>
        {
            var a = disk with { InstanceId = @"SCSI\DISK\A", ParentId = @"SCSI\DISK\B" };
            var b = a with { InstanceId = a.ParentId!, ParentId = a.InstanceId };
            Assert(!UsbConnection.Check(a, [a]).Confirmed);
            Assert(!UsbConnection.Check(a, [a, b]).Confirmed);
            return Task.CompletedTask;
        });

        await check("Selecting a USB parent expands a reviewable plan in child-first order", () =>
        {
            var plan = CleanupPlan.Create([adapter], tree);
            Assert(plan.AddedChildren == 2);
            Assert(plan.Devices.Select(d => d.InstanceId).SequenceEqual([volume.InstanceId, uasDisk.InstanceId, adapter.InstanceId]));
            Assert(!DevicePolicy.CheckForRemoval(adapter, tree).Allowed);
            return Task.CompletedTask;
        });

        await check("Present, disabled or unreadable children block the parent in both modes", () =>
        {
            foreach (var child in new[] { volume with { IsPresent = true }, volume with { ConfigFlags = 1 },
                         volume with { IsPresent = null }, volume with { ConfigFlags = null } })
                foreach (var scope in Enum.GetValues<CleanupScope>())
                    Assert(!DevicePolicy.Check(adapter, [adapter, uasDisk, child], scope).Allowed);
            return Task.CompletedTask;
        });

        await check("Children of a manually disabled ancestor stay protected even if their own flags are clear", () =>
        {
            var disabledParent = adapter with { IsPresent = true, ProblemCode = 22, ConfigFlags = 1 };
            foreach (var scope in Enum.GetValues<CleanupScope>())
                Assert(!DevicePolicy.Check(uasDisk, [disabledParent, uasDisk], scope).Allowed);
            return Task.CompletedTask;
        });

        await check("The service itself orders reviewed children before parents", async () =>
        {
            var child = volume with { ParentId = adapter.InstanceId };
            var backend = new FakeBackend([adapter, child], [adapter], [adapter], []);
            var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([adapter, child]);
            Assert(backend.Removed.SequenceEqual([child.InstanceId, adapter.InstanceId]));
            Assert(result.All(r => r.Status == RemovalStatus.Removed));
        });

        await check("A parent passed without its children never implicitly removes them", async () =>
        {
            var backend = new FakeBackend(tree);
            var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([adapter]);
            Assert(result.Single().Status == RemovalStatus.Skipped);
            Assert(backend.Removed.Count == 0);
        });

        await check("A failed child removal prevents its parent from being removed", async () =>
        {
            var child = volume with { ParentId = adapter.InstanceId };
            var backend = new FakeBackend([adapter, child], [adapter, child], [adapter, child]);
            var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([adapter, child]);
            Assert(backend.Removed.SequenceEqual([child.InstanceId]));
            Assert(result[0].Status == RemovalStatus.Failed && result[1].Status == RemovalStatus.Skipped);
        });

        await check("A newly discovered child is never added to an already confirmed removal plan", async () =>
        {
            var plan = CleanupPlan.Create([adapter], [adapter]);
            var child = volume with { ParentId = adapter.InstanceId };
            var backend = new FakeBackend([adapter, child]);
            var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync(plan.Devices);
            Assert(result.Single().Status == RemovalStatus.Skipped);
            Assert(backend.Removed.Count == 0);
        });

        await check("Non-USB children require manual mode before they can be included in a parent plan", () =>
        {
            var child = volume with { InstanceId = @"PCI\VEN_TEST\OLD", ParentId = adapter.InstanceId };
            Assert(!DevicePolicy.Check(adapter, [adapter, child]).Allowed);
            var plan = CleanupPlan.Create([adapter], [adapter, child], CleanupScope.AllDisconnected);
            Assert(plan.AddedChildren == 1 && plan.Devices.Count == 2);
            return Task.CompletedTask;
        });

        await check("The backend only receives non-USB IDs when explicit manual scope is enabled", async () =>
        {
            var other = disk with { InstanceId = @"PCI\NETWORK_ADAPTER\REPLACED" };
            var blocked = new FakeBackend([other]);
            var skip = await new CleanupService(blocked, new MemoryAudit()).RemoveSelectedAsync([other]);
            Assert(skip.Single().Status == RemovalStatus.Skipped && blocked.Removed.Count == 0);
            var allowed = new FakeBackend([other], []);
            var removed = await new CleanupService(allowed, new MemoryAudit(), CleanupScope.AllDisconnected).RemoveSelectedAsync([other]);
            Assert(removed.Single().Status == RemovalStatus.Removed && allowed.Removed.SequenceEqual([other.InstanceId]));
        });

        await check("A lost USB classification at revalidation blocks default-scope removal", async () =>
        {
            var reviewed = uasDisk with { BusTypeGuid = UsbConnection.UsbBusType };
            var now = reviewed with { BusTypeGuid = UsbConnection.PciBusType, ParentId = null };
            var backend = new FakeBackend([now]);
            var result = await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([reviewed]);
            Assert(result.Single().Status == RemovalStatus.Skipped && backend.Removed.Count == 0);
        });

        await check("Cyclic removal selections abort before invoking native removal", async () =>
        {
            var a = usb with { InstanceId = @"USB\A\OLD", ParentId = @"USB\B\OLD" };
            var b = usb with { InstanceId = a.ParentId!, ParentId = a.InstanceId };
            Assert(!DevicePolicy.Check(a, [a, b]).Allowed);
            var backend = new FakeBackend([a, b]);
            bool failed = false;
            try { await new CleanupService(backend, new MemoryAudit()).RemoveSelectedAsync([a, b]); }
            catch (InvalidOperationException) { failed = true; }
            Assert(failed && backend.Removed.Count == 0);
        });
    }

    private static void Assert(bool condition)
    {
        if (!condition) throw new InvalidOperationException("USB cleanup assertion failed.");
    }
}
