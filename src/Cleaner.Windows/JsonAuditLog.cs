using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using Cleaner.Core;

namespace Cleaner.Windows;

internal sealed class JsonAuditLog : IAuditLog
{
    public static string LogDirectory => AppStorage.LogDirectory;

    public string FilePath { get; }
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public JsonAuditLog()
    {
        Directory.CreateDirectory(LogDirectory);
        FilePath = Path.Combine(LogDirectory, $"cleanup-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.jsonl");
    }

    public void Write(AuditEntry entry)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry, Options) + Environment.NewLine);
        using var file = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.Read);
        file.Write(bytes);
        file.Flush(flushToDisk: true);
    }
}
