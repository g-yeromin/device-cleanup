using Cleaner.Core;

namespace Cleaner.Windows;

internal static class AppStorage
{
#if PORTABLE
    internal const bool IsPortable = true;
#else
    internal const bool IsPortable = false;
#endif
    private static readonly StorageLayout Layout = StorageLayout.Create(AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), IsPortable);

    internal static string SettingsFile => Layout.SettingsFile;
    internal static string LogDirectory => Layout.LogDirectory;
}
