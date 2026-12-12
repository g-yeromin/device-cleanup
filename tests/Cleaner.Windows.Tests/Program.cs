using Cleaner.Core;
using Cleaner.Windows;

internal static class WindowsChecks
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Run this read-only integration check on Windows.");
        if (args.Contains("--selection"))
        {
            SelectionScenarios.Run();
            return;
        }
        var snapshot = new WindowsDeviceBackend().GetSnapshot();
        Check(snapshot.Count > 0, "SetupAPI returned device records");
        Check(snapshot.All(d => !string.IsNullOrWhiteSpace(d.InstanceId)), "Every enumerated record has an instance ID");
        Check(snapshot.Select(d => d.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == snapshot.Count,
            "Device instance IDs are unique");
        Check(snapshot.Any(d => d.IsPresent == true), "Native presence properties identify connected devices");
        var assessment = ScanReport.Assess(snapshot);
        Check(assessment.All(a => a.Device.IsPresent != true), "Connected records are excluded from the review list");
        Check(assessment.Where(a => a.Eligibility.Allowed).All(a => a.Device.IsPresent == false),
            "Every offered record has confirmed disconnected state");
        Console.WriteLine($"PASS: read-only native scan; records={snapshot.Count}, present={snapshot.Count(d => d.IsPresent == true)}, " +
            $"disconnected={snapshot.Count(d => d.IsPresent == false)}, unknown={snapshot.Count(d => d.IsPresent is null)}. " +
            "No removal API was called; device IDs and names are not logged.");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Console.WriteLine("PASS: " + name);
    }
}
