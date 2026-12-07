using Cleaner.Core;

namespace Cleaner.Windows;

internal static class LocalizedDialogs
{
    internal static bool Confirm(Form owner, string message, AppPalette palette)
        => Ask(owner, L.T("ConfirmTitle"), message, L.T("ConfirmRemove"), L.T("Cancel"), palette, danger: true);

    internal static bool Ask(Form owner, string title, string message, string acceptText, string cancelText,
        AppPalette palette, bool danger = false)
    {
        using var dialog = new Form
        {
            Text = title, Font = owner.Font, StartPosition = FormStartPosition.CenterParent,
            Icon = owner.Icon,
            ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
            BackColor = palette.Window, ForeColor = palette.Text, AutoScaleMode = AutoScaleMode.Dpi
        };
        var area = Screen.FromControl(owner).WorkingArea;
        double scale = owner.DeviceDpi / 96.0;
        dialog.Size = new(Math.Min((int)(700 * scale), area.Width - 32), Math.Min((int)(540 * scale), area.Height - 32));
        dialog.MinimumSize = new(Math.Min((int)(480 * scale), dialog.Width), Math.Min((int)(300 * scale), dialog.Height));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(20), ColumnCount = 1, RowCount = 2, BackColor = palette.Window };
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        var text = new TextBox { Text = message, Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
            ScrollBars = ScrollBars.Vertical, WordWrap = true, BorderStyle = BorderStyle.None,
            BackColor = palette.Surface, ForeColor = palette.Text, Margin = new(0, 0, 0, 16) };
        layout.Controls.Add(text, 0, 0);
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = palette.Window };
        var cancel = new ModernButton { Text = cancelText, DialogResult = DialogResult.No, Palette = palette };
        var remove = new ModernButton { Text = acceptText, DialogResult = DialogResult.Yes, Palette = palette,
            Appearance = danger ? ButtonAppearance.Danger : ButtonAppearance.Accent };
        actions.Controls.AddRange([cancel, remove]);
        layout.Controls.Add(actions, 0, 1);
        dialog.Controls.Add(layout);
        // Keep the conservative default: Enter or Escape must not remove devices.
        dialog.AcceptButton = cancel;
        dialog.CancelButton = cancel;
        dialog.Shown += (_, _) =>
        {
            NativeAppearance.ApplyWindow(dialog, palette.Dark);
            NativeAppearance.ApplyScrollbars(text, palette.Dark);
            cancel.Select();
        };
        return dialog.ShowDialog(owner) == DialogResult.Yes;
    }
}
