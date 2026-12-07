using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Cleaner.Windows;

internal static class DrawingTools
{
    internal static GraphicsPath Rounded(RectangleF rectangle, float radius)
    {
        float diameter = Math.Min(radius * 2, Math.Min(rectangle.Width, rectangle.Height));
        var path = new GraphicsPath();
        path.AddArc(rectangle.X, rectangle.Y, diameter, diameter, 180, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Y, diameter, diameter, 270, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rectangle.X, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class SurfacePanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal AppPalette Palette { get; set; } = AppPalette.Light;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Raised { get; set; }

    internal SurfacePanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        Padding = new(1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = DrawingTools.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), 7 * DeviceDpi / 96f);
        using var fill = new SolidBrush(Raised ? Palette.Raised : Palette.Surface);
        using var border = new Pen(Palette.Border);
        e.Graphics.FillPath(fill, shape);
        e.Graphics.DrawPath(border, shape);
    }
}

internal enum ButtonAppearance { Standard, Accent, Danger, Quiet }

internal sealed class ModernButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal AppPalette Palette { get; set; } = AppPalette.Light;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal ButtonAppearance Appearance { get; set; }
    private bool _hover;
    private bool _pressed;

    internal ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new(13, 7, 13, 7);
        Margin = new(0, 0, 8, 0);
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        return new(text.Width + Padding.Horizontal + 4, Math.Max(text.Height + Padding.Vertical, (int)Math.Round(34 * DeviceDpi / 96.0)));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? Palette.Window);
        bool accent = Appearance == ButtonAppearance.Accent && Enabled;
        bool quiet = Appearance == ButtonAppearance.Quiet;
        Color background = accent ? Palette.Accent : Palette.Surface;
        if (quiet && !_hover) background = Parent?.BackColor ?? Palette.Window;
        if (_hover && Enabled && !accent) background = Palette.Hover;
        if (_pressed && Enabled) background = Palette.Selection;
        if (!Enabled) background = Palette.Raised;
        Color foreground = !Enabled ? Palette.Muted : accent && !_pressed ? Palette.AccentText
            : Appearance == ButtonAppearance.Danger ? Palette.Danger : Palette.Text;
        using var shape = DrawingTools.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), 5 * DeviceDpi / 96f);
        using var fill = new SolidBrush(background);
        e.Graphics.FillPath(fill, shape);
        if (!quiet && !accent)
        {
            using var border = new Pen(Palette.Border);
            e.Graphics.DrawPath(border, shape);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4), foreground, background);
    }
}

internal sealed class ModernCheckBox : CheckBox
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal AppPalette Palette { get; set; } = AppPalette.Light;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool Switch { get; set; }

    internal ModernCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = true;
        Margin = new(0, 4, 20, 4);
        Padding = new(0, 3, 0, 3);
        Cursor = Cursors.Hand;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        int icon = (int)Math.Round((Switch ? 38 : 17) * DeviceDpi / 96.0);
        return new(text.Width + icon + (int)Math.Round(10 * DeviceDpi / 96.0), Math.Max(text.Height + Padding.Vertical, (int)Math.Round(26 * DeviceDpi / 96.0)));
    }

    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Palette.Window);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float scale = DeviceDpi / 96f;
        float width = (Switch ? 36 : 16) * scale;
        float height = (Switch ? 19 : 16) * scale;
        var bounds = new RectangleF(.5f, (Height - height) / 2, width, height);
        using var shape = DrawingTools.Rounded(bounds, (Switch ? 10 : 4) * scale);
        using var fill = new SolidBrush(Checked && Enabled ? Palette.Accent : Palette.Surface);
        using var border = new Pen(Checked && Enabled ? Palette.Accent : Palette.Muted);
        e.Graphics.FillPath(fill, shape);
        e.Graphics.DrawPath(border, shape);
        if (Switch)
        {
            float diameter = 11 * scale;
            float x = Checked ? bounds.Right - diameter - 4 * scale : bounds.Left + 4 * scale;
            using var knob = new SolidBrush(Checked && Enabled ? Palette.AccentText : Palette.Muted);
            e.Graphics.FillEllipse(knob, x, bounds.Top + (height - diameter) / 2, diameter, diameter);
        }
        else if (Checked)
        {
            using var check = new Pen(Enabled ? Palette.AccentText : Palette.Muted, 1.8f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            e.Graphics.DrawLines(check, new PointF[] { new(bounds.Left + 4 * scale, bounds.Top + 8 * scale),
                new(bounds.Left + 7 * scale, bounds.Top + 11 * scale), new(bounds.Left + 12 * scale, bounds.Top + 5 * scale) });
        }
        var textBounds = new Rectangle((int)Math.Ceiling(width + 10 * scale), 0, Width - (int)Math.Ceiling(width + 10 * scale), Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, Enabled ? Palette.Text : Palette.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -1), Palette.Text, Palette.Window);
    }
}

internal sealed class DeviceGrid : DataGridView
{
    internal DeviceGrid() { DoubleBuffered = true; }
}
