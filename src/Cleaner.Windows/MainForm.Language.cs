using Cleaner.Core;

namespace Cleaner.Windows;

internal sealed partial class MainForm
{
    private readonly LanguagePicker _languageSelector = new();

    private void ConfigureLanguageSelector()
    {
        _languageSelector.SetLanguages([
            new("uk", "Українська"), new("en", "English"), new("fr", "Français"), new("de", "Deutsch"), new("es", "Español")
        ], L.Language);
        _languageSelector.SelectedLanguageChanged += (_, _) =>
        {
            if (_languageSelector.SelectedCode == L.Language) return;
            L.SetLanguage(_languageSelector.SelectedCode);
            ApplyLanguage();
            try { UiPreferences.Save(_themeSwitch.Checked, L.Language); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            { AppendActivity(L.T("SettingsSaveFailed", ex.Message)); }
        };
    }

    private static string DeviceClass(DeviceInfo device) => string.IsNullOrWhiteSpace(device.ClassName) ? L.T("UnknownClass") : device.ClassName;

    private void ApplyLanguage()
    {
        _scan.Text = L.T("Scan");
        _remove.Text = L.T("RemoveSelected");
        _markVisible.Text = L.T("SelectVisible");
        _clear.Text = L.T("ClearSelection");
        _export.Text = L.T("ExportCsv");
        _logs.Text = L.T("LogsFolder");
        _updates.Text = L.T(_checkingUpdates ? "CheckingUpdates" : "CheckUpdates");
        _search.PlaceholderText = L.T("Search");
        _showSkipped.Text = L.T("ShowSkipped");
        _includeOther.Text = L.T("IncludeOther");
        _themeSwitch.Text = L.T("DarkTheme");
        _languageSelector.SetPrompt(L.T("Language"));
        _inspectorToggle.Text = L.T(_workspace.Panel2Collapsed ? "InspectorOpen" : "InspectorClose");
        _detailsTab.Text = L.T("DetailsTab");
        _activityTab.Text = L.T("ActivityTab");
        foreach (var (column, key) in new[] { ("DeviceName", "ColumnDevice"), ("ClassName", "ColumnClass"),
                     ("Interface", "ColumnInterface"), ("Decision", "ColumnStatus"), ("InstanceId", "ColumnId") })
            _grid.Columns[column]!.HeaderText = L.T(key);
        string? currentId = (_grid.CurrentRow?.Tag as DeviceAssessment)?.Device.InstanceId;
        int firstVisible = _grid.FirstDisplayedScrollingRowIndex;
        if (_snapshot.Count > 0) ReassessDevices(clearSelection: false);
        else { _summary.Text = L.T("Welcome"); PopulateGrid(); }
        if (currentId is not null)
        {
            var row = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Tag is DeviceAssessment a && a.Device.InstanceId == currentId);
            if (row is not null) _grid.CurrentCell = row.Cells[1];
        }
        if (firstVisible >= 0 && _grid.Rows.Count > 0)
            _grid.FirstDisplayedScrollingRowIndex = Math.Min(firstVisible, _grid.Rows.Count - 1);
        UpdateDetails();
        UpdateActions();
        PerformLayout();
    }
}
