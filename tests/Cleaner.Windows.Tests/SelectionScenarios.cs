using System.Diagnostics;
using System.Runtime.InteropServices;
using Cleaner.Core;
using Cleaner.Windows;

internal static class SelectionScenarios
{
    internal static void Run()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        L.SetLanguage("en");
        var backend = new FakeBackend();
        using var form = new MainForm(backend);
        Exception? failure = null;
        // Use the application's real message loop/synchronization context. A
        // modeless Show/DoEvents harness can resume ScanAsync on a worker thread.
        form.Shown += (_, _) => form.BeginInvoke((Action)(() =>
        {
            try { ExerciseSelection(form, backend); }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        }));
        Application.Run(form);
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static void ExerciseSelection(MainForm form, FakeBackend backend)
    {
        Check(SynchronizationContext.Current is WindowsFormsSynchronizationContext,
            "UI checks run inside the Windows Forms message loop");
        Control.CheckForIllegalCrossThreadCalls = true;
        var controls = Descendants(form).ToArray();
        var grid = controls.OfType<DataGridView>().Single();
        var scan = controls.OfType<Button>().Single(b => b.Text == L.T("Scan"));
        var remove = controls.OfType<Button>().Single(b => b.Text == L.T("RemoveSelected"));
        scan.PerformClick();
        var timer = Stopwatch.StartNew();
        while ((!scan.Enabled || !grid.Enabled) && timer.Elapsed < TimeSpan.FromSeconds(15))
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        Check(scan.Enabled && grid.Enabled && grid.Rows.Count == 2, "Synthetic scan shows the two eligible USB records");
        var first = grid.Rows[0];
        var second = grid.Rows[1];

        Click(grid, first.Index, 0, glyph: false);
        Check(Marked(first) && remove.Enabled, "Clicking checkbox-cell padding selects immediately and enables removal review");
        Click(grid, first.Index, 0, glyph: false);
        Check(!Marked(first) && !remove.Enabled, "Clicking the same cell again clears the selection immediately");
        Click(grid, first.Index, 0, glyph: true);
        Check(Marked(first), "Clicking the painted checkbox toggles once without reverting");
        Click(grid, second.Index, 0, glyph: true);
        Check(Marked(first) && Marked(second), "The first click on another row immediately marks that device");
        Click(grid, second.Index, 1, glyph: false);
        Check(Marked(first) && Marked(second), "Clicking device text only changes row focus");
        Click(grid, second.Index, 0, glyph: true, right: true);
        Check(Marked(second), "Right-clicking does not toggle the selection");
        grid.CurrentCell = first.Cells[0];
        Space(grid);
        Check(!Marked(first) && Marked(second), "Space clears only the focused checkbox");
        Space(grid);
        Check(Marked(first), "Space can select the focused checkbox again");

        // All selection paths must feed the actual MainForm selection set.
        var clear = controls.OfType<Button>().Single(b => b.Text == L.T("ClearSelection"));
        clear.PerformClick();
        Check(grid.Rows.Cast<DataGridViewRow>().All(r => !Marked(r)) && !remove.Enabled,
            "Clear selection resets values and the removal-review action after mouse and keyboard input");
        controls.OfType<CheckBox>().Single(b => b.Text == L.T("ShowSkipped")).Checked = true;
        var blocked = grid.Rows.Cast<DataGridViewRow>().Single(r => r.Tag is DeviceAssessment { Eligibility.Allowed: false });
        Click(grid, blocked.Index, 0, glyph: false);
        Click(grid, blocked.Index, 0, glyph: true);
        grid.CurrentCell = blocked.Cells[0];
        Space(grid);
        Check(!Marked(blocked) && !remove.Enabled, "Mouse and Space cannot select a manually disabled record");
        var eligible = grid.Rows.Cast<DataGridViewRow>().First(r => r.Tag is DeviceAssessment { Eligibility.Allowed: true });
        grid.Enabled = false;
        Click(grid, eligible.Index, 0, glyph: true);
        grid.CurrentCell = eligible.Cells[0];
        Space(grid);
        Check(!Marked(eligible) && !remove.Enabled, "A disabled grid cannot change device selection");
        grid.Enabled = true;
        Check(backend.RemovalCalls == 0, "UI regression checks never invoke device removal");
        Console.WriteLine("PASS: 14 Windows UI selection checks using synthetic devices; no real device was changed.");
    }

    private static bool Marked(DataGridViewRow row) => row.Cells[0].Value is true;
    private static IEnumerable<Control> Descendants(Control root) => root.Controls.Cast<Control>()
        .SelectMany(c => new[] { c }.Concat(Descendants(c)));
    private static void Click(DataGridView grid, int row, int column, bool glyph, bool right = false)
    {
        var bounds = grid.GetCellDisplayRectangle(column, row, true);
        int x = glyph ? bounds.Left + bounds.Width / 2 : bounds.Left + 3;
        int y = bounds.Top + bounds.Height / 2;
        var hit = grid.HitTest(x, y);
        if (hit.RowIndex != row || hit.ColumnIndex != column) throw new InvalidOperationException("UI click missed the intended cell.");
        nint location = (nint)((y << 16) | (x & 0xffff));
        SendMessage(grid.Handle, right ? 0x0204u : 0x0201u, right ? 2 : 1, location);
        SendMessage(grid.Handle, right ? 0x0205u : 0x0202u, 0, location);
        Application.DoEvents();
    }
    private static void Space(DataGridView grid)
    {
        grid.Focus();
        foreach (uint messageId in new[] { 0x0100u, 0x0101u })
        {
            var message = Message.Create(grid.Handle, (int)messageId, (nint)Keys.Space, 1);
            if (!grid.PreProcessMessage(ref message)) SendMessage(grid.Handle, messageId, (nint)Keys.Space, 1);
        }
        Application.DoEvents();
    }
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Console.WriteLine("PASS: " + name);
    }
    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    private sealed class FakeBackend : IDeviceBackend
    {
        internal int RemovalCalls { get; private set; }
        public IReadOnlyList<DeviceInfo> GetSnapshot()
        {
            var usb = new DeviceInfo(@"USB\VID_0000&PID_0000\TEST_A", "Test USB A", "USB", Guid.Empty, false, 45, 0, null);
            return [usb, usb with { InstanceId = @"USB\VID_0000&PID_0000\TEST_B", Name = "Test USB B" },
                usb with { InstanceId = @"USB\VID_0000&PID_0000\DISABLED", Name = "Test disabled", ProblemCode = 22, ConfigFlags = 1 }];
        }
        public Task<NativeRemoval> RemoveAsync(string instanceId)
        {
            RemovalCalls++;
            throw new InvalidOperationException("Device removal is forbidden in UI regression checks.");
        }
    }
}
