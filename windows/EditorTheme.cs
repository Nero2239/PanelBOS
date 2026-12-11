using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace PhoneBox;

static class EditorTheme
{
    public static readonly Color Deep = Color.FromArgb(11, 37, 67);
    public static readonly Color Panel = Color.FromArgb(24, 61, 92);
    public static readonly Color Ice = Color.FromArgb(232, 249, 255);

    public static void Apply(Control control)
    {
        switch (control)
        {
            case TabPage:
            case TableLayoutPanel:
            case FlowLayoutPanel:
                control.BackColor = Panel;
                control.ForeColor = Ice;
                break;
            case ComboBox:
            case TextBoxBase:
            case NumericUpDown:
                control.BackColor = Deep;
                control.ForeColor = Ice;
                break;
            case Label:
            case CheckBox:
                control.ForeColor = Ice;
                break;
        }

        foreach (Control child in control.Controls) Apply(child);
    }

    public static void Tabs(TabControl tabs)
    {
        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabs.Padding = new Point(13, 6);
        tabs.DrawItem += (_, args) =>
        {
            var bounds = tabs.GetTabRect(args.Index);
            Glass(args.Graphics, bounds, args.Index == tabs.SelectedIndex);
            TextRenderer.DrawText(args.Graphics, tabs.TabPages[args.Index].Text, tabs.Font, bounds, Ice,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        };
    }

    public static void Glass(Graphics graphics, Rectangle bounds, bool selected = false)
    {
        if (bounds.Width < 2 || bounds.Height < 2) return;
        using var paint = new LinearGradientBrush(bounds, Color.LightBlue, Deep, LinearGradientMode.Vertical)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = selected
                    ? [Color.FromArgb(79, 155, 171), Color.FromArgb(40, 102, 133), Color.FromArgb(18, 74, 107), Color.FromArgb(23, 94, 119)]
                    : [Color.FromArgb(74, 124, 155), Color.FromArgb(45, 91, 124), Color.FromArgb(26, 62, 91), Color.FromArgb(32, 75, 105)],
                Positions = [0f, .45f, .47f, 1f]
            }
        };
        graphics.FillRectangle(paint, bounds);
        using var edge = new Pen(selected ? Color.PaleTurquoise : Color.FromArgb(122, 183, 208));
        graphics.DrawRectangle(edge, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
    }

    public sealed class Header : Label
    {
        protected override void OnPaintBackground(PaintEventArgs e) => Glass(e.Graphics, ClientRectangle);
    }

    public sealed class Tile : Button
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string Caption { get; set; } = "";
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool Selected { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Glass(e.Graphics, ClientRectangle, Selected);
            var content = Rectangle.Inflate(ClientRectangle, -6, -6);
            var label = TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            var top = new Rectangle(content.X, content.Y + 3, content.Width, 17);
            var bottom = new Rectangle(content.X, content.Y + 23, content.Width, Math.Max(16, content.Height - 23));
            TextRenderer.DrawText(e.Graphics, Caption, Font, top, Color.FromArgb(167, 222, 240), label);
            TextRenderer.DrawText(e.Graphics, Text, Font, bottom, Ice, label);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, content);
        }
    }
}
