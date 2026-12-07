using Cleaner.Core;
using System.Security.Principal;

namespace Cleaner.Windows;

internal static class Program
{
    internal static string DisplayVersion => typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    [STAThread]
    private static void Main()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        ApplicationConfiguration.Initialize();
        L.SetLanguage(UiPreferences.LoadLanguage());
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            MessageBox.Show(L.T("AdminRequired"), L.T("AdminTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var iconStream = typeof(Program).Assembly.GetManifestResourceStream("DeviceCleanup.App.ico")
            ?? throw new InvalidOperationException("Application icon resource is missing.");
        using var icon = new Icon(iconStream);
        using var window = new MainForm(new WindowsDeviceBackend()) { Icon = icon };
        Application.Run(window);
    }
}
