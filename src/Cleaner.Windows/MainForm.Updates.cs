using System.Diagnostics;
using Cleaner.Core;

namespace Cleaner.Windows;

internal sealed partial class MainForm
{
    private readonly Button _updates = ActionButton(L.T("CheckUpdates"), false);
    private readonly GitHubReleaseChecker _updateChecker = new(Program.DisplayVersion);
    private readonly CancellationTokenSource _updateCancellation = new();
    private bool _checkingUpdates;

    private async Task CheckUpdatesAsync()
    {
        if (_busy || _checkingUpdates) return;
        _checkingUpdates = true;
        _updates.Text = L.T("CheckingUpdates");
        UpdateActions();
        var cancellation = _updateCancellation.Token;
        try
        {
            var release = await _updateChecker.CheckAsync(cancellation);
            if (IsDisposed || Disposing) return;
            if (release is null)
            {
                MessageBox.Show(this, L.T("NoStableRelease"), L.T("UpdatesTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!release.IsNewerThan(Version.Parse(Program.DisplayVersion)))
            {
                MessageBox.Show(this, L.T("NoNewerVersion", Program.DisplayVersion, release.DisplayVersion),
                    L.T("UpdatesTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool open = LocalizedDialogs.Ask(this, L.T("UpdateAvailableTitle"),
                L.T("UpdateAvailableMessage", Program.DisplayVersion, release.DisplayVersion),
                L.T("OpenRelease"), L.T("Later"), _palette);
            if (open)
            {
                try { Process.Start(new ProcessStartInfo(GitHubReleaseChecker.ReleasePage.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                { MessageBox.Show(this, L.T("UpdateBrowserFailed"), L.T("UpdatesTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or UpdateCheckException or ObjectDisposedException)
        {
            if (IsDisposed || Disposing || cancellation.IsCancellationRequested) return;
            string key = ex switch
            {
                UpdateCheckException { Reason: UpdateFailure.RateLimited } => "UpdateRateLimited",
                UpdateCheckException { Reason: UpdateFailure.InvalidResponse } => "UpdateInvalidResponse",
                OperationCanceledException => "UpdateTimedOut",
                _ => "UpdateCheckFailed"
            };
            string message = L.T(key);
            AppendActivity(message);
            MessageBox.Show(this, message, L.T("UpdatesTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                _checkingUpdates = false;
                _updates.Text = L.T("CheckUpdates");
                UpdateActions();
            }
        }
    }
}
