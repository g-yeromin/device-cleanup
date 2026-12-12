using System.Diagnostics;
using System.Text;
using Cleaner.Core;

namespace Cleaner.Windows;

internal sealed partial class MainForm : Form
{
    private readonly IDeviceBackend _backend;
    private readonly Button _scan = ActionButton(L.T("Scan"), true);
    private readonly Button _remove = ActionButton(L.T("RemoveSelected"), false);
    private readonly Button _markVisible = ActionButton(L.T("SelectVisible"), false);
    private readonly Button _clear = ActionButton(L.T("ClearSelection"), false);
    private readonly Button _export = ActionButton(L.T("ExportCsv"), false);
    private readonly Button _logs = ActionButton(L.T("LogsFolder"), false);
    private readonly TextBox _search = new() { Dock = DockStyle.Fill, PlaceholderText = L.T("Search"), BorderStyle = BorderStyle.None };
    private readonly ModernCheckBox _showSkipped = new() { AutoSize = true, Text = L.T("ShowSkipped"), Margin = new(0, 6, 0, 3) };
    private readonly ModernCheckBox _includeOther = new() { AutoSize = true, Text = L.T("IncludeOther"), Margin = new(0, 6, 18, 3) };
    private readonly TextBox _details = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
        ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(245, 247, 250),
        Text = L.T("DetailsHint") };
    private readonly Label _summary = new() { AutoSize = true, Text = L.T("Welcome"), Padding = new(0, 5, 0, 5) };
    private readonly Label _selection = new() { AutoSize = true, Text = L.T("SelectedCount", 0), Padding = new(0, 8, 8, 0) };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Height = 6, Style = ProgressBarStyle.Marquee, Visible = false };
    private readonly TextBox _activity = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
        BackColor = Color.FromArgb(245, 247, 250), BorderStyle = BorderStyle.None };
    private readonly DeviceGrid _grid = new() { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
        BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
        // The themed checkbox uses the whole cell as its hit target. Disable the
        // native edit/toggle path so one click cannot toggle it a second time.
        EditMode = DataGridViewEditMode.EditProgrammatically,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
        ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText };
    private List<DeviceInfo> _candidates = [];
    private List<DeviceAssessment> _assessments = [];
    private List<DeviceInfo> _snapshot = [];
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);
    private bool _busy;
    private bool _populating;
    private CleanupScope CurrentScope => _includeOther.Checked ? CleanupScope.AllDisconnected : CleanupScope.UsbOnly;

    public MainForm(IDeviceBackend backend)
    {
        _backend = backend;
        Text = AppStorage.IsPortable ? $"Device Cleanup Portable · {Program.DisplayVersion}" : $"Device Cleanup · {Program.DisplayVersion}";
        Font = new Font("Segoe UI Variable Text", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(960, 600);
        ClientSize = new Size(1440, 900);
        _themeSwitch.Checked = UiPreferences.LoadDarkTheme();
        BuildLayout();
        ConfigureGrid();
        ConfigureLanguageSelector();
        ApplyLanguage();
        ApplyTheme();

        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _grid.CellValueChanged += (_, e) =>
        {
            if (_populating || e.RowIndex < 0 || e.ColumnIndex != 0) return;
            var row = _grid.Rows[e.RowIndex];
            if (row.Tag is not DeviceAssessment assessment) return;
            var device = assessment.Device;
            if (row.Cells[0].Value is true && assessment.Eligibility.Allowed) _selected.Add(device.InstanceId);
            else _selected.Remove(device.InstanceId);
            UpdateActions();
        };
        _grid.CellMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ToggleDeviceSelection(e.RowIndex, e.ColumnIndex);
        };
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Space || e.Modifiers != Keys.None || _grid.CurrentCell is not { ColumnIndex: 0 } cell) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            ToggleDeviceSelection(cell.RowIndex, cell.ColumnIndex);
        };
        _grid.SelectionChanged += (_, _) => UpdateDetails();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex > 0) ShowInspector(log: false); };
        _themeSwitch.CheckedChanged += (_, _) =>
        {
            ApplyTheme();
            try { UiPreferences.SaveDarkTheme(_themeSwitch.Checked); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            { AppendActivity(L.T("SettingsSaveFailed", ex.Message)); }
        };
        _inspectorToggle.Click += (_, _) =>
        {
            if (_workspace.Panel2Collapsed) ShowInspector(log: false);
            else { _workspace.Panel2Collapsed = true; _inspectorToggle.Text = L.T("InspectorOpen"); }
        };
        _detailsTab.Click += (_, _) => ShowInspector(log: false);
        _activityTab.Click += (_, _) => ShowInspector(log: true);
        Shown += (_, _) => { FitInitialWindow(); CompactRows(); };
        DpiChanged += (_, _) => { CompactRows(); ApplyTheme(); };
        HandleCreated += (_, _) => ApplyTheme();
        _grid.HandleCreated += (_, _) => NativeAppearance.ApplyScrollbars(_grid, _themeSwitch.Checked);
        _details.HandleCreated += (_, _) => NativeAppearance.ApplyScrollbars(_details, _themeSwitch.Checked);
        _activity.HandleCreated += (_, _) => NativeAppearance.ApplyScrollbars(_activity, _themeSwitch.Checked);
        _search.TextChanged += (_, _) => PopulateGrid();
        _showSkipped.CheckedChanged += (_, _) => PopulateGrid();
        _includeOther.CheckedChanged += (_, _) =>
        {
            if (_snapshot.Count == 0) return;
            ReassessDevices();
            AppendActivity(_includeOther.Checked
                ? L.T("ModeAll")
                : L.T("ModeUsb"));
            SaveScanReport();
        };
        _scan.Click += async (_, _) => await ScanAsync();
        _updates.Click += async (_, _) => await CheckUpdatesAsync();
        FormClosed += (_, _) =>
        {
            _updateCancellation.Cancel();
            _updateChecker.Dispose();
            _updateCancellation.Dispose();
        };
        _remove.Click += async (_, _) => await RemoveAsync();
        _markVisible.Click += (_, _) =>
        {
            foreach (DataGridViewRow row in _grid.Rows)
                if (row.Tag is DeviceAssessment { Eligibility.Allowed: true } assessment) _selected.Add(assessment.Device.InstanceId);
            PopulateGrid();
        };
        _clear.Click += (_, _) => { _selected.Clear(); PopulateGrid(); };
        _export.Click += (_, _) => ExportCsv();
        _logs.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(JsonAuditLog.LogDirectory);
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { JsonAuditLog.LogDirectory }, UseShellExecute = true });
            }
            catch (Exception ex) { ShowError(ex); }
        };
        FormClosing += (_, e) =>
        {
            if (!_busy) return;
            e.Cancel = true;
            MessageBox.Show(this, L.T("BusyWait"), Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        UpdateActions();
    }

    private async Task ScanAsync()
    {
        SetBusy(true);
        try { await RefreshDevicesAsync(); }
        catch (Exception ex)
        {
            _candidates.Clear();
            _assessments.Clear();
            _snapshot.Clear();
            _selected.Clear();
            PopulateGrid();
            _summary.Text = L.T("ScanFailed");
            ShowError(ex);
        }
        finally { SetBusy(false); }
    }

    private async Task RefreshDevicesAsync()
    {
        _summary.Text = L.T("Scanning");
        _snapshot = (await Task.Run(_backend.GetSnapshot)).ToList();
        ReassessDevices();
        AppendActivity(L.T("ScanDone", _candidates.Count));
        foreach (var group in _assessments.Where(a => !a.Eligibility.Allowed).GroupBy(a => a.Eligibility.Reason))
            AppendActivity(L.T("SkippedGroup", group.Count(), group.Key));
        SaveScanReport();
    }

    private void ReassessDevices(bool clearSelection = true)
    {
        _assessments = ScanReport.Assess(_snapshot, CurrentScope).ToList();
        _candidates = _assessments.Where(a => a.Eligibility.Allowed).Select(a => a.Device).ToList();
        if (clearSelection) _selected.Clear();
        if (_candidates.Count == 0) _showSkipped.Checked = true;
        PopulateGrid();
        int absent = _snapshot.Count(d => d.IsPresent == false);
        int unknown = _snapshot.Count(d => d.IsPresent is null);
        _summary.Text = L.T("Summary", absent, _candidates.Count, absent - _candidates.Count) +
            (unknown > 0 ? L.T("UnknownSummary", unknown) : "");
    }

    private void SaveScanReport()
    {
        try { AppendActivity(L.T("ScanReport", JsonScanReport.Save(_snapshot, _assessments, CurrentScope))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            AppendActivity(L.T("SaveScanFailed", ex.Message));
        }
    }

    private async Task RemoveAsync()
    {
        _grid.EndEdit();
        var requested = _candidates.Where(d => _selected.Contains(d.InstanceId)).ToList();
        if (requested.Count == 0) return;
        CleanupPlan plan;
        try { plan = CleanupPlan.Create(requested, _snapshot, CurrentScope); }
        catch (InvalidOperationException ex) { ShowError(ex); return; }
        var selected = plan.Devices;
        // Make the complete plan visible and selected before the confirmation.
        // No child is removed unless it is included in this reviewed plan.
        _selected.Clear();
        _selected.UnionWith(selected.Select(d => d.InstanceId));
        _showSkipped.Checked = false;
        _search.Clear();
        PopulateGrid();
        int nonUsb = selected.Count(d => !UsbConnection.Check(d, _snapshot).Confirmed);
        string additional = plan.AddedChildren > 0 ? L.T("AddedChildren", plan.AddedChildren) + " " : "";
        if (nonUsb > 0) additional += L.T("NonUsbSelected", nonUsb) + " ";
        string examples = string.Join(Environment.NewLine, selected.Take(5).Select(d => "• " + d.Name + Environment.NewLine + "  " + d.InstanceId));
        if (selected.Count > 5) examples += Environment.NewLine + L.T("MoreEntries", selected.Count - 5);
        string confirmation = L.T("ConfirmCount", selected.Count) + Environment.NewLine + Environment.NewLine + examples +
            Environment.NewLine + Environment.NewLine + additional + Environment.NewLine + Environment.NewLine + L.T("ConfirmWarning");
        if (!LocalizedDialogs.Confirm(this, confirmation, _palette)) return;

        SetBusy(true);
        // Clear all stale selectable entries before performing any OS mutation.
        _candidates.Clear();
        _assessments.Clear();
        _snapshot.Clear();
        _selected.Clear();
        PopulateGrid();
        try
        {
            var audit = new JsonAuditLog();
            AppendActivity(L.T("LogPath", audit.FilePath));
            var service = new CleanupService(_backend, audit, CurrentScope);
            var progress = new Progress<RemovalResult>(r => AppendActivity($"{StatusName(r.Status)} — {r.Name}: {r.Message}"));
            var results = await service.RemoveSelectedAsync(selected, progress);
            string summary = L.T("RemovalSummary", results.Count(r => r.Status == RemovalStatus.Removed),
                results.Count(r => r.Status == RemovalStatus.Skipped), results.Count(r => r.Status == RemovalStatus.Failed),
                results.Count(r => r.Status == RemovalStatus.RestartRequired));
            AppendActivity(summary);
            await RefreshDevicesAsync();
            MessageBox.Show(this, summary + Environment.NewLine + L.T("MoreLog"), L.T("ResultTitle"),
                MessageBoxButtons.OK, results.Any(r => r.Status == RemovalStatus.Failed) ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _candidates.Clear();
            _assessments.Clear();
            _snapshot.Clear();
            _selected.Clear();
            PopulateGrid();
            _summary.Text = L.T("OperationStopped");
            ShowError(ex, mayHaveRemoved: true);
        }
        finally { SetBusy(false); }
    }

    private void PopulateGrid()
    {
        _populating = true;
        try
        {
            _grid.Rows.Clear();
            string query = _search.Text.Trim();
            foreach (var assessment in _assessments.Where(a => (_showSkipped.Checked || a.Eligibility.Allowed) &&
                         (query.Length == 0 || a.Device.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                          DeviceClass(a.Device).Contains(query, StringComparison.OrdinalIgnoreCase) ||
                          a.Device.InstanceId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                          a.Eligibility.Reason.Contains(query, StringComparison.OrdinalIgnoreCase))))
            {
                var device = assessment.Device;
                int index = _grid.Rows.Add(_selected.Contains(device.InstanceId), device.Name, DeviceClass(device),
                    assessment.Usb.Confirmed ? "USB" : L.T("Other"), assessment.Eligibility.Allowed
                        ? assessment.Usb.Confirmed ? L.T("Ready") : L.T("ManualSelection") : L.T("SkippedStatus"), device.InstanceId);
                var row = _grid.Rows[index];
                row.Tag = assessment;
                row.Cells[0].ReadOnly = !assessment.Eligibility.Allowed;
                row.Cells[0].ToolTipText = assessment.Eligibility.Allowed ? L.T("SelectForRemoval") : L.T("RemovalBlocked");
                row.Cells[1].ToolTipText = device.Name;
                row.Cells[2].ToolTipText = DeviceClass(device);
                row.Cells[3].ToolTipText = assessment.Usb.Evidence;
                row.Cells[4].ToolTipText = assessment.Eligibility.Reason;
                row.Cells[5].ToolTipText = device.InstanceId;
                row.Height = CompactRowHeight;
                row.DefaultCellStyle.ForeColor = assessment.Eligibility.Allowed ? _palette.Text : _palette.Muted;
            }
        }
        finally { _populating = false; }
        UpdateActions();
        UpdateDetails();
    }

    private void ToggleDeviceSelection(int rowIndex, int columnIndex)
    {
        if (_busy || _populating || !_grid.Enabled || rowIndex < 0 || columnIndex != 0 || rowIndex >= _grid.Rows.Count) return;
        var row = _grid.Rows[rowIndex];
        if (row.Tag is not DeviceAssessment { Eligibility.Allowed: true } || row.Cells[0].ReadOnly) return;
        row.Cells[0].Value = row.Cells[0].Value is not true;
    }

    private void UpdateDetails()
    {
        if (_grid.CurrentRow?.Tag is not DeviceAssessment assessment)
        {
            _details.Text = L.T("DetailsHint");
            return;
        }
        var device = assessment.Device;
        string present = device.IsPresent switch { true => L.T("Yes"), false => L.T("No"), _ => L.T("Unknown") };
        string problem = device.ProblemCode?.ToString() ?? (device.ProblemCodeUnavailableForPhantom
            ? L.T("PhantomPropertyAbsent") : L.T("ReadFailed"));
        _details.Text = $"{device.Name} — {assessment.Eligibility.Reason}{Environment.NewLine}" +
            L.T("PresenceLine", present, problem, device.ConfigFlags?.ToString("X8") ?? L.T("Unknown")) +
            $"{Environment.NewLine}USB: {assessment.Usb.Evidence}" +
            $"{Environment.NewLine}ID: {device.InstanceId}{Environment.NewLine}{device.ReadDiagnostics}";
    }

    private void ExportCsv()
    {
        using var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"disconnected-{DateTime.Now:yyyyMMdd-HHmmss}.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            // Prefix cells starting with formula characters to keep spreadsheet exports inert.
            static string Cell(string value)
            {
                var leading = value.TrimStart();
                if (leading.Length > 0 && "=+-@".Contains(leading[0])) value = "'" + value;
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }
            var lines = new List<string> { "Name,Class,InstanceId,IsPresent,ProblemCode,ConfigFlags,Allowed,Reason,ReadDiagnostics,UsbConfirmed,UsbEvidence,ParentId,ClassGuid,BusTypeGuid,EnumeratorName,LocationPaths,Scope" };
            lines.AddRange(_assessments.Select(a => string.Join(",", new[]
            {
                a.Device.Name, a.Device.ClassName, a.Device.InstanceId, a.Device.IsPresent?.ToString() ?? "unknown",
                a.Device.ProblemCode?.ToString() ?? "unavailable", a.Device.ConfigFlags?.ToString("X8") ?? "unknown",
                a.Eligibility.Allowed.ToString(), a.Eligibility.Reason, a.Device.ReadDiagnostics,
                a.Usb.Confirmed.ToString(), a.Usb.Evidence, a.Device.ParentId ?? "", a.Device.ClassGuid.ToString(),
                a.Device.BusTypeGuid?.ToString() ?? "", a.Device.EnumeratorName ?? "", string.Join(" | ", a.Device.LocationPaths), CurrentScope.ToString()
            }.Select(Cell))));
            File.WriteAllLines(dialog.FileName, lines, new UTF8Encoding(true));
            AppendActivity(L.T("CsvSaved", dialog.FileName));
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void SetBusy(bool value)
    {
        _busy = value;
        _progress.Visible = value;
        UseWaitCursor = value;
        UpdateActions();
    }

    private void UpdateActions()
    {
        _scan.Enabled = !_busy && !_checkingUpdates;
        _updates.Enabled = !_busy && !_checkingUpdates;
        _search.Enabled = !_busy;
        _showSkipped.Enabled = !_busy;
        _includeOther.Enabled = !_busy;
        _languageSelector.Enabled = !_busy;
        _grid.Enabled = !_busy;
        _remove.Enabled = !_busy && !_checkingUpdates && _selected.Count > 0;
        _markVisible.Enabled = !_busy && _grid.Rows.Cast<DataGridViewRow>().Any(r => r.Tag is DeviceAssessment { Eligibility.Allowed: true });
        _clear.Enabled = !_busy && _selected.Count > 0;
        _export.Enabled = !_busy && _assessments.Count > 0;
        _logs.Enabled = !_busy;
        int visibleSelected = _grid.Rows.Cast<DataGridViewRow>().Count(r => r.Tag is DeviceAssessment a && _selected.Contains(a.Device.InstanceId));
        int hidden = _selected.Count - visibleSelected;
        _selection.Text = L.T("SelectedCount", _selected.Count) + (hidden > 0 ? L.T("HiddenSelection", hidden) : "");
    }

    private void AppendActivity(string text) => _activity.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");

    private void ShowError(Exception ex, bool mayHaveRemoved = false)
    {
        AppendActivity(L.T("ErrorPrefix", ex.Message));
        ShowInspector(log: true);
        string details = mayHaveRemoved ? Environment.NewLine + L.T("PartialWarning") : "";
        MessageBox.Show(this, ex.Message + details,
            L.T("IncompleteTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private static string StatusName(RemovalStatus status) => status switch
    {
        RemovalStatus.Removed => L.T("RemovedStatus"),
        RemovalStatus.Skipped => L.T("SkippedStatus"),
        RemovalStatus.RestartRequired => L.T("RestartStatus"),
        _ => L.T("FailedStatus")
    };

    private static ModernButton ActionButton(string text, bool primary) => new()
    {
        Text = text,
        Appearance = primary ? ButtonAppearance.Accent : ButtonAppearance.Standard
    };
}
