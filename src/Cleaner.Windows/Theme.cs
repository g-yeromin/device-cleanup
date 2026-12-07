using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
using Cleaner.Core;

namespace Cleaner.Windows;

internal sealed record AppPalette(bool Dark, Color Window, Color Surface, Color Raised, Color Text, Color Muted,
    Color Border, Color Divider, Color Accent, Color AccentText, Color Hover, Color Selection, Color SelectionText, Color Danger)
{
    internal static AppPalette Light { get; } = new(false,
        Color.FromArgb(243, 243, 243), Color.White, Color.FromArgb(249, 249, 249),
        Color.FromArgb(26, 26, 26), Color.FromArgb(96, 96, 96), Color.FromArgb(215, 215, 215),
        Color.FromArgb(237, 237, 237), Color.FromArgb(0, 95, 184), Color.White,
        Color.FromArgb(239, 239, 239), Color.FromArgb(224, 239, 252), Color.FromArgb(16, 49, 77), Color.FromArgb(164, 38, 44));

    internal static AppPalette DarkTheme { get; } = new(true,
        Color.FromArgb(32, 32, 32), Color.FromArgb(43, 43, 43), Color.FromArgb(48, 48, 48),
        Color.FromArgb(245, 245, 245), Color.FromArgb(180, 180, 180), Color.FromArgb(72, 72, 72),
        Color.FromArgb(58, 58, 58), Color.FromArgb(96, 205, 255), Color.FromArgb(0, 43, 63),
        Color.FromArgb(58, 58, 58), Color.FromArgb(30, 65, 87), Color.FromArgb(237, 247, 255), Color.FromArgb(255, 153, 164));
}

internal static class UiPreferences
{
    private sealed record Settings(bool DarkTheme, string? Language = null);
    private static string FilePath => AppStorage.SettingsFile;

    internal static bool LoadDarkTheme()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
                if (settings is not null) return settings.DarkTheme;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException) { }
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return false; }
    }

    internal static void SaveDarkTheme(bool dark)
        => Save(dark, L.Language);

    internal static string LoadLanguage()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
                if (!string.IsNullOrWhiteSpace(settings?.Language)) return L.Normalize(settings.Language);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException) { }
        return L.Normalize(System.Globalization.CultureInfo.CurrentUICulture.Name);
    }

    internal static void Save(bool dark, string language)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(new Settings(dark, L.Normalize(language))));
        File.Move(temporary, FilePath, overwrite: true);
    }
}

internal static class NativeAppearance
{
    internal static void ApplyWindow(Form form, bool dark)
    {
        if (!form.IsHandleCreated) return;
        int enabled = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        int corners = 2;
        _ = DwmSetWindowAttribute(form.Handle, 33, ref corners, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE
    }

    internal static void ApplyScrollbars(Control control, bool dark)
    {
        if (control.IsHandleCreated)
            _ = SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : "Explorer", null);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string appName, string? idList);
}
