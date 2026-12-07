using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Cleaner.Core;

namespace Cleaner.Windows;

internal static class JsonScanReport
{
    public static string Save(IReadOnlyList<DeviceInfo> snapshot, IReadOnlyList<DeviceAssessment> assessments, CleanupScope scope)
    {
        Directory.CreateDirectory(JsonAuditLog.LogDirectory);
        string path = Path.Combine(JsonAuditLog.LogDirectory, $"scan-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
        var report = new
        {
            SchemaVersion = 2,
            Language = L.Language,
            Scope = scope.ToString(),
            AppVersion = Application.ProductVersion,
            ScannedAt = DateTimeOffset.Now,
            Windows = RuntimeInformation.OSDescription,
            Architecture = RuntimeInformation.OSArchitecture.ToString(),
            TotalDevices = snapshot.Count,
            Present = snapshot.Count(d => d.IsPresent == true),
            Disconnected = snapshot.Count(d => d.IsPresent == false),
            UnknownPresence = snapshot.Count(d => d.IsPresent is null),
            Eligible = assessments.Count(a => a.Eligibility.Allowed),
            Devices = assessments,
            AllDevices = snapshot
        };
        File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }), new UTF8Encoding(false));
        return path;
    }
}
