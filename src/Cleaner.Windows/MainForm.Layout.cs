using System.Drawing.Drawing2D;
using Cleaner.Core;

namespace Cleaner.Windows;

internal sealed partial class MainForm
{
    private readonly ModernCheckBox _themeSwitch = new() { Text = L.T("DarkTheme"), Switch = true, Margin = new(0) };
    private readonly ModernButton _inspectorToggle = new() { Text = L.T("InspectorOpen"), Appearance = ButtonAppearance.Quiet, Margin = new(0) };
    private readonly ModernButton _detailsTab = new() { Text = L.T("DetailsTab"), Appearance = ButtonAppearance.Quiet };
    private readonly ModernButton _activityTab = new() { Text = L.T("ActivityTab"), Appearance = ButtonAppearance.Quiet };
    private readonly SplitContainer _workspace = new()
    {
        Size = new Size(1000, 600), Orientation = Orientation.Horizontal, SplitterDistance = 430,
        Panel1MinSize = 120, Panel2MinSize = 100, FixedPanel = FixedPanel.Panel2,
        SplitterWidth = 6, Panel2Collapsed = true, Dock = DockStyle.Fill, Margin = new(0), TabStop = false
    };
    private AppPalette _palette = AppPalette.Light;
    private int CompactRowHeight => Math.Max(_grid.Font.Height + 7, (int)Math.Round(26 * DeviceDpi / 96.0));

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(20, 12, 20, 14), ColumnCount = 1, RowCount = 7 };
        for (int i = 0; i < root.RowCount; i++) root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles[4] = new(SizeType.Absolute, 4);
        root.RowStyles[5] = new(SizeType.Percent, 100);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, Margin = new(0, 0, 0, 12) };
        header.ColumnStyles.Add(new(SizeType.Percent, 100));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        header.ColumnStyles.Add(new(SizeType.AutoSize));
        header.Controls.Add(new Label { Text = "Device Cleanup", AutoSize = true, Font = new Font("Segoe UI Variable Display", 18, FontStyle.Bold),
            Anchor = AnchorStyles.Left, Margin = new(0), Padding = new(0, 0, 0, 2) }, 0, 0);
        header.Controls.Add(new Label { Text = AppStorage.IsPortable ? $"v{Program.DisplayVersion} · Portable" : $"v{Program.DisplayVersion}", AutoSize = true, Tag = "muted", Anchor = AnchorStyles.Right,
            Margin = new(0, 0, 20, 0) }, 1, 0);
        _themeSwitch.Anchor = AnchorStyles.Right;
        _updates.Anchor = AnchorStyles.Right;
        ((ModernButton)_updates).Appearance = ButtonAppearance.Quiet;
        header.Controls.Add(_updates, 2, 0);
        header.Controls.Add(_languageSelector, 3, 0);
        header.Controls.Add(_themeSwitch, 4, 0);
        root.Controls.Add(header, 0, 0);

        var toolbar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new(0, 0, 0, 6) };
        toolbar.ColumnStyles.Add(new(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new(SizeType.Percent, 100));
        var commands = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new(0, 0, 8, 0), Dock = DockStyle.Fill };
        commands.Controls.AddRange([_scan, _export, _logs]);
        toolbar.Controls.Add(commands, 0, 0);
        var searchSurface = new SurfacePanel { Dock = DockStyle.Fill, Padding = new(11, 7, 11, 5), Margin = new(0), MinimumSize = new(220, 34) };
        searchSurface.Controls.Add(_search);
        toolbar.Controls.Add(searchSurface, 1, 0);
        root.Controls.Add(toolbar, 0, 1);

        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new(0), Padding = new(0), WrapContents = true };
        options.Controls.AddRange([_includeOther, _showSkipped]);
        root.Controls.Add(options, 0, 2);
        _summary.Tag = "muted";
        _summary.Margin = new(0, 0, 0, 4);
        _summary.Padding = new(0, 2, 0, 3);
        root.Controls.Add(_summary, 0, 3);
        root.Controls.Add(_progress, 0, 4);

        var gridSurface = new SurfacePanel { Dock = DockStyle.Fill, Margin = new(0), Padding = new(1) };
        _grid.Margin = new(0);
        gridSurface.Controls.Add(_grid);
        _workspace.Panel1.Controls.Add(gridSurface);

        var inspectorSurface = new SurfacePanel { Dock = DockStyle.Fill, Padding = new(12, 5, 12, 8), Margin = new(0) };
        var inspectorLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new(0) };
        inspectorLayout.RowStyles.Add(new(SizeType.AutoSize));
        inspectorLayout.RowStyles.Add(new(SizeType.Percent, 100));
        var tabs = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new(0, 0, 0, 4), WrapContents = false };
        _detailsTab.Padding = _activityTab.Padding = new(10, 4, 10, 4);
        tabs.Controls.AddRange([_detailsTab, _activityTab]);
        inspectorLayout.Controls.Add(tabs, 0, 0);
        var inspectorContent = new Panel { Dock = DockStyle.Fill, Margin = new(0) };
        _details.BorderStyle = _activity.BorderStyle = BorderStyle.None;
        _details.ScrollBars = ScrollBars.Vertical;
        _activity.ScrollBars = ScrollBars.Both;
        _activity.WordWrap = false;
        _activity.Font = new Font("Consolas", 9);
        inspectorContent.Controls.AddRange([_details, _activity]);
        _activity.Visible = false;
        inspectorLayout.Controls.Add(inspectorContent, 0, 1);
        inspectorSurface.Controls.Add(inspectorLayout);
        _workspace.Panel2.Controls.Add(inspectorSurface);
        root.Controls.Add(_workspace, 0, 5);

        var footer = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 3, Margin = new(0, 10, 0, 0) };
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.AutoSize));
        var selectionActions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = new(0) };
        ((ModernButton)_remove).Appearance = ButtonAppearance.Danger;
        ((ModernButton)_clear).Appearance = ButtonAppearance.Quiet;
        selectionActions.Controls.AddRange([_remove, _markVisible, _clear]);
        footer.Controls.Add(selectionActions, 0, 0);
        _selection.Tag = "muted";
        _selection.Anchor = AnchorStyles.Right;
        _selection.Padding = new(0);
        _selection.Margin = new(8, 0, 12, 0);
        footer.Controls.Add(_selection, 1, 0);
        footer.Controls.Add(_inspectorToggle, 2, 0);
        root.Controls.Add(footer, 0, 6);
        Controls.Add(root);
    }

    private void ConfigureGrid()
    {
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ShowCellToolTips = true;
        _grid.RowTemplate.MinimumHeight = 20;
        _grid.RowTemplate.Height = CompactRowHeight;
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Selected", HeaderText = "", Width = 38,
            Resizable = DataGridViewTriState.False, SortMode = DataGridViewColumnSortMode.NotSortable });
        AddTextColumn("DeviceName", L.T("ColumnDevice"), 30, 170);
        AddTextColumn("ClassName", L.T("ColumnClass"), 11, 80);
        AddTextColumn("Interface", L.T("ColumnInterface"), 9, 80);
        AddTextColumn("Decision", L.T("ColumnStatus"), 13, 110);
        AddTextColumn("InstanceId", L.T("ColumnId"), 37, 180);
        _grid.ColumnHeadersDefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
        _grid.ColumnHeadersDefaultCellStyle.Padding = new(8, 7, 8, 7);
        _grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _grid.DefaultCellStyle.Padding = new(8, 0, 8, 0);
        _grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        _grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        _grid.Columns[0].DefaultCellStyle.Padding = new(0);
        _grid.Columns[0].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || _grid.Rows[e.RowIndex].Tag is not DeviceAssessment assessment) return;
            e.ToolTipText = e.ColumnIndex == 4 ? assessment.Eligibility.Reason
                : _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? "";
        };
        _grid.CellPainting += PaintGridCheckBox;
    }

    private void AddTextColumn(string name, string title, float weight, int minimumWidth) =>
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = title, ReadOnly = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weight, MinimumWidth = minimumWidth });

    private void CompactRows()
    {
        _grid.RowTemplate.Height = CompactRowHeight;
        foreach (DataGridViewRow row in _grid.Rows) row.Height = CompactRowHeight;
    }

    private void FitInitialWindow()
    {
        var area = Screen.FromControl(this).WorkingArea;
        double scale = DeviceDpi / 96.0;
        int margin = (int)Math.Round(24 * scale);
        // Fit the monitor's working area, including smaller laptop screens.
        MinimumSize = new(Math.Min((int)(960 * scale), area.Width), Math.Min((int)(600 * scale), area.Height));
        Size = new(Math.Min((int)(1440 * scale), area.Width - margin), Math.Min((int)(940 * scale), area.Height - margin));
        Location = new(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
    }

    private void ShowInspector(bool log)
    {
        bool wasClosed = _workspace.Panel2Collapsed;
        _workspace.Panel2Collapsed = false;
        if (wasClosed)
        {
            int height = (int)Math.Round(170 * DeviceDpi / 96.0);
            int distance = Math.Clamp(_workspace.Height - height, _workspace.Panel1MinSize,
                Math.Max(_workspace.Panel1MinSize, _workspace.Height - _workspace.Panel2MinSize - _workspace.SplitterWidth));
            _workspace.SplitterDistance = distance;
        }
        _details.Visible = !log;
        _activity.Visible = log;
        if (log) _activity.BringToFront(); else _details.BringToFront();
        _detailsTab.Appearance = log ? ButtonAppearance.Quiet : ButtonAppearance.Standard;
        _activityTab.Appearance = log ? ButtonAppearance.Standard : ButtonAppearance.Quiet;
        _detailsTab.Invalidate();
        _activityTab.Invalidate();
        _inspectorToggle.Text = L.T("InspectorClose");
    }

    private void ApplyTheme()
    {
        _palette = _themeSwitch.Checked ? AppPalette.DarkTheme : AppPalette.Light;
        BackColor = _palette.Window;
        ForeColor = _palette.Text;
        void Apply(Control control)
        {
            if (control is SurfacePanel surface)
            {
                surface.Palette = _palette;
                surface.BackColor = _palette.Surface;
            }
            else if (control is TextBox or ComboBox)
            {
                control.BackColor = _palette.Surface;
                control.ForeColor = _palette.Text;
            }
            else
            {
                control.BackColor = control.Parent?.BackColor ?? _palette.Window;
                control.ForeColor = control.Tag as string == "muted" ? _palette.Muted : _palette.Text;
            }
            if (control is ModernButton button) button.Palette = _palette;
            if (control is ModernCheckBox checkBox) checkBox.Palette = _palette;
            if (control is LanguagePicker picker) picker.ApplyPalette(_palette);
            foreach (Control child in control.Controls) Apply(child);
            control.Invalidate();
        }
        foreach (Control control in Controls) Apply(control);
        _grid.BackgroundColor = _palette.Surface;
        _grid.GridColor = _palette.Divider;
        _grid.DefaultCellStyle.BackColor = _palette.Surface;
        _grid.DefaultCellStyle.ForeColor = _palette.Text;
        _grid.DefaultCellStyle.SelectionBackColor = _palette.Selection;
        _grid.DefaultCellStyle.SelectionForeColor = _palette.SelectionText;
        _grid.AlternatingRowsDefaultCellStyle.BackColor = _palette.Raised;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = _palette.Raised;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = _palette.Muted;
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = _palette.Raised;
        _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = _palette.Muted;
        foreach (DataGridViewRow row in _grid.Rows)
            row.DefaultCellStyle.ForeColor = row.Tag is DeviceAssessment { Eligibility.Allowed: false } ? _palette.Muted : _palette.Text;
        NativeAppearance.ApplyWindow(this, _themeSwitch.Checked);
        NativeAppearance.ApplyScrollbars(_grid, _themeSwitch.Checked);
        NativeAppearance.ApplyScrollbars(_details, _themeSwitch.Checked);
        NativeAppearance.ApplyScrollbars(_activity, _themeSwitch.Checked);
        _grid.Invalidate();
    }

    private void PaintGridCheckBox(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 0 || e.Graphics is not { } graphics) return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool enabled = _grid.Enabled && !_grid.Rows[e.RowIndex].Cells[0].ReadOnly;
        bool marked = e.Value is true;
        float scale = DeviceDpi / 96f;
        float size = 14 * scale;
        var box = new RectangleF(e.CellBounds.Left + (e.CellBounds.Width - size) / 2, e.CellBounds.Top + (e.CellBounds.Height - size) / 2, size, size);
        using var shape = DrawingTools.Rounded(box, 3 * scale);
        using var fill = new SolidBrush(marked && enabled ? _palette.Accent : _palette.Surface);
        using var border = new Pen(marked && enabled ? _palette.Accent : enabled ? _palette.Muted : _palette.Border);
        graphics.FillPath(fill, shape);
        graphics.DrawPath(border, shape);
        if (marked)
        {
            using var pen = new Pen(enabled ? _palette.AccentText : _palette.Muted, 1.7f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawLines(pen, new PointF[] { new(box.Left + 3 * scale, box.Top + 7 * scale),
                new(box.Left + 6 * scale, box.Top + 10 * scale), new(box.Left + 11 * scale, box.Top + 4 * scale) });
        }
        e.Handled = true;
    }
}
