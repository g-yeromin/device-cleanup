using System.Drawing.Drawing2D;

namespace Cleaner.Windows;

internal sealed record LanguageOption(string Code, string Name);

internal sealed class LanguagePicker : Control
{
    private readonly RoundedLanguageMenu _menu = new()
    {
        ShowImageMargin = false, ShowCheckMargin = false, DropShadowEnabled = true, Padding = new(5), AutoClose = true
    };
    private readonly ToolTip _tooltip = new() { InitialDelay = 350, ReshowDelay = 100 };
    private LanguageOption[] _languages = [];
    private AppPalette _palette = AppPalette.Light;
    private string _selectedCode = "en";
    private bool _hover;
    private bool _expanded;
    private bool _skipNextClick;

    internal string SelectedCode => _selectedCode;
    private string SelectedName => _languages.FirstOrDefault(l => l.Code == _selectedCode)?.Name ?? _selectedCode;
    internal event EventHandler? SelectedLanguageChanged;

    internal LanguagePicker()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new(188, 34);
        Margin = new(0, 0, 18, 0);
        Anchor = AnchorStyles.Right;
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ComboBox;
        _menu.Closing += (_, e) =>
        {
            // AutoClose processes the outside mouse-down before this control's
            // Click event. Treat a click on the picker as closing, not reopening.
            if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked &&
                (MouseButtons & MouseButtons.Left) != 0 && IsHandleCreated && RectangleToScreen(ClientRectangle).Contains(Cursor.Position))
                _skipNextClick = true;
        };
        _menu.Closed += (_, _) => { _expanded = false; Invalidate(); };
    }

    internal void SetLanguages(IEnumerable<LanguageOption> languages, string selectedCode)
    {
        _languages = languages.ToArray();
        _selectedCode = _languages.First(l => l.Code == selectedCode).Code;
        Invalidate();
    }

    internal void SetPrompt(string prompt)
    {
        AccessibleName = prompt;
        _tooltip.SetToolTip(this, prompt);
    }

    internal void ApplyPalette(AppPalette palette)
    {
        _palette = palette;
        _menu.BackColor = palette.Surface;
        _menu.ForeColor = palette.Text;
        _menu.Renderer = new LanguageMenuRenderer(palette);
        _menu.Invalidate(invalidateChildren: true);
        Invalidate();
    }

    private void OpenMenu(bool keyboard = false)
    {
        if (!Enabled || _languages.Length == 0) return;
        if (_menu.Visible) { _menu.Close(); return; }
        float scale = DeviceDpi / 96f;
        _menu.SuspendLayout();
        // Dispose old items explicitly; rebuilding also picks up the current DPI.
        var oldItems = _menu.Items.Cast<ToolStripItem>().ToArray();
        _menu.Items.Clear();
        foreach (var item in oldItems) item.Dispose();
        _menu.Font = Font;
        _menu.Padding = new((int)Math.Round(5 * scale));
        int width = Math.Max((int)Math.Round(226 * scale), _languages.Max(l =>
            TextRenderer.MeasureText(l.Name, Font).Width) + (int)Math.Round(64 * scale));
        int height = Math.Max((int)Math.Round(36 * scale), Font.Height + (int)Math.Round(12 * scale));
        foreach (var language in _languages)
        {
            var item = new ToolStripMenuItem(language.Name)
            {
                AutoSize = false, Size = new(width, height), Checked = language.Code == _selectedCode,
                CheckOnClick = false, Tag = language.Code, AccessibleName = language.Name
            };
            item.Click += (_, _) => Choose(language.Code);
            _menu.Items.Add(item);
        }
        _menu.ResumeLayout(performLayout: true);
        _expanded = true;
        Invalidate();
        _menu.Show(this, new Point(Width, Height + (int)Math.Round(6 * scale)), ToolStripDropDownDirection.BelowLeft);
        if (keyboard)
        {
            var current = _menu.Items.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Checked);
            current?.Select();
        }
    }

    private void Choose(string code)
    {
        _menu.Close(ToolStripDropDownCloseReason.ItemClicked);
        if (_selectedCode != code)
        {
            _selectedCode = code;
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            SelectedLanguageChanged?.Invoke(this, EventArgs.Empty);
        }
        if (CanFocus) Focus();
    }

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Down or Keys.Up or Keys.F4 or Keys.Enter or Keys.Space
        || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Down or Keys.Up or Keys.F4 or Keys.Enter or Keys.Space)
        {
            _skipNextClick = false;
            OpenMenu(keyboard: true);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        if (_skipNextClick) { _skipNextClick = false; return; }
        OpenMenu();
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _skipNextClick = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e)
    {
        if (!Enabled) _menu.Close();
        Invalidate();
        base.OnEnabledChanged(e);
    }
    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        _menu.Close();
        base.OnDpiChangedAfterParent(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(Parent?.BackColor ?? _palette.Window);
        if (Width < 2 || Height < 2) return;
        float scale = DeviceDpi / 96f;
        Color text = Enabled ? _palette.Text : _palette.Muted;
        Color background = !Enabled ? _palette.Raised : _hover || _expanded ? _palette.Hover : _palette.Surface;
        using var shape = DrawingTools.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), 6 * scale);
        using var fill = new SolidBrush(background);
        using var border = new Pen(Enabled && (Focused || _expanded) ? _palette.Accent : _palette.Border);
        graphics.FillPath(fill, shape);
        graphics.DrawPath(border, shape);

        // Vector globe: no emoji, flag, or font-specific glyph is required.
        float diameter = 17 * scale;
        float x = 12 * scale;
        float y = (Height - diameter) / 2;
        using var icon = new Pen(text, 1.25f * scale);
        graphics.DrawEllipse(icon, x, y, diameter, diameter);
        graphics.DrawEllipse(icon, x + 5 * scale, y, 7 * scale, diameter);
        graphics.DrawLine(icon, x, y + diameter / 2, x + diameter, y + diameter / 2);

        var textBounds = new Rectangle((int)Math.Round(39 * scale), 0,
            Math.Max(0, Width - (int)Math.Round(68 * scale)), Height);
        TextRenderer.DrawText(graphics, SelectedName, Font, textBounds, text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        float arrowX = Width - 20 * scale;
        float arrowY = Height / 2f;
        float direction = _expanded ? -1 : 1;
        using var chevron = new Pen(text, 1.4f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawLines(chevron, new PointF[] { new(arrowX, arrowY - 2 * direction * scale),
            new(arrowX + 4 * scale, arrowY + 2 * direction * scale), new(arrowX + 8 * scale, arrowY - 2 * direction * scale) });
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(ClientRectangle, -4, -4), text, background);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new PickerAccessibleObject(this);

    private sealed class PickerAccessibleObject(LanguagePicker owner) : ControlAccessibleObject(owner)
    {
        public override string? Value { get => owner.SelectedName; set { } }
        public override AccessibleStates State => base.State | (owner._expanded ? AccessibleStates.Expanded : AccessibleStates.Collapsed);
        public override string? DefaultAction => owner.AccessibleName;
        public override void DoDefaultAction() { if (owner.Enabled) owner.OpenMenu(keyboard: true); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _menu.Dispose(); _tooltip.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed class RoundedLanguageMenu : ContextMenuStrip
{
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using var shape = DrawingTools.Rounded(new RectangleF(0, 0, Width, Height), 8 * DeviceDpi / 96f);
        var previous = Region;
        Region = new Region(shape);
        previous?.Dispose();
    }
}

internal sealed class LanguageMenuRenderer(AppPalette palette) : ToolStripRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(palette.Surface);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip.Width < 2 || e.ToolStrip.Height < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = DrawingTools.Rounded(new RectangleF(.5f, .5f, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), 8 * e.ToolStrip.DeviceDpi / 96f);
        using var border = new Pen(palette.Border);
        e.Graphics.DrawPath(border, shape);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item is not ToolStripMenuItem item) return;
        float scale = (e.ToolStrip?.DeviceDpi ?? e.Item.Owner?.DeviceDpi ?? 96) / 96f;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (item.Selected || item.Checked)
        {
            using var shape = DrawingTools.Rounded(new RectangleF(1, 1, item.Width - 2, item.Height - 2), 4 * scale);
            using var fill = new SolidBrush(item.Selected ? palette.Hover : palette.Selection);
            e.Graphics.FillPath(fill, shape);
        }
        if (item.Checked)
        {
            float x = item.Width - 26 * scale;
            float y = item.Height / 2f;
            using var check = new Pen(palette.Accent, 1.8f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawLines(check, new PointF[] { new(x, y), new(x + 4 * scale, y + 4 * scale), new(x + 11 * scale, y - 4 * scale) });
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        float scale = (e.ToolStrip?.DeviceDpi ?? e.Item.Owner?.DeviceDpi ?? 96) / 96f;
        var bounds = new Rectangle((int)Math.Round(12 * scale), 0, Math.Max(0, e.Item.Width - (int)Math.Round(48 * scale)), e.Item.Height);
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, e.Item.Enabled ? palette.Text : palette.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
}
