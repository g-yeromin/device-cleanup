namespace Cleaner.Core;

public sealed record StorageLayout(bool IsPortable, string DataDirectory)
{
    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public string LogDirectory => Path.Combine(DataDirectory, "Logs");

    public static StorageLayout Create(string applicationDirectory, string localAppDataDirectory, bool portable)
    {
        string directory = portable
            ? Path.Combine(Path.GetFullPath(applicationDirectory), "Data")
            : Path.Combine(Path.GetFullPath(localAppDataDirectory), "UnpluggedDeviceCleaner");
        return new(portable, directory);
    }
}
