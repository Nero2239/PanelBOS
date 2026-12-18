using System.Drawing.Drawing2D;

namespace PhoneBox;

static class EditorTheme
{
    public static readonly Color Deep = Color.FromArgb(12, 39, 69), Panel = Color.FromArgb(29, 72, 104),
        Ice = Color.FromArgb(237, 251, 255), Aqua = Color.FromArgb(125, 247, 255);
    internal static Bitmap LoadMascot()
    {
        using var file = typeof(EditorTheme).Assembly.GetManifestResourceStream("panel/nozomi.png")!;
        using var image = new Bitmap(file);
        return new Bitmap(image);
    }

    public static void Apply(Control control)
    {
        switch (control)
        {
            case TabPage or FlowLayoutPanel or TableLayoutPanel:
                control.BackColor = Panel;
                break;
            case ComboBox box:
                box.FlatStyle = FlatStyle.Flat;
                box.BackColor = Deep;
                break;
            case TextBoxBase or NumericUpDown:
                control.BackColor = Deep;
                break;
        }
        control.ForeColor = Ice;
        foreach (Control child in control.Controls) Apply(child);
    }

    static GraphicsPath Round(Rectangle r, int d)
    {
        d = Math.Clamp(d, 1, Math.Max(1, Math.Min(r.Width, r.Height)));
        GraphicsPath p = new();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void Frame(Graphics g, Rectangle rect, int d, bool selected = false, bool green = false, bool subtle = false)
    {
        if (rect.Width < 10 || rect.Height < 10) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = Rectangle.Inflate(rect, -3, -3);
        using var path = Round(r, d);
        using var shade = new Pen(selected ? Color.FromArgb(215, 0, 244, 255) : Color.FromArgb(100, 0, 12, 32), 5);
        g.DrawPath(shade, path);
        using var fill = new LinearGradientBrush(r, Ice, Deep, 90f)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = green ? [Color.FromArgb(122, 248, 187), Color.FromArgb(21, 163, 117), Color.FromArgb(6, 115, 84), Color.FromArgb(45, 194, 128)]
                  : selected ? [Color.FromArgb(120, 218, 241), Color.FromArgb(48, 134, 175), Color.FromArgb(16, 75, 119), Color.FromArgb(27, 154, 187)]
                  : subtle ? [Color.FromArgb(77, 136, 168), Color.FromArgb(42, 94, 127), Panel, Color.FromArgb(35, 87, 118)]
                  : [Color.FromArgb(88, 164, 200), Color.FromArgb(48, 115, 151), Color.FromArgb(25, 74, 110), Color.FromArgb(45, 114, 146)],
                Positions = [0, .33f, .62f, 1]
            }
        };
        g.FillPath(fill, path);
        using var rim = new Pen(selected ? Aqua : green ? Color.Aquamarine : Color.FromArgb(177, 211, 230), selected ? 2.6f : 1.3f);
        g.DrawPath(rim, path);
        if (selected)
        {
            using var neon = new Pen(Color.LightCyan, 1.6f);
            using var glow = Round(Rectangle.Inflate(r, -5, -5), d - 7);
            g.DrawPath(neon, glow);
        }
        using var inner = Round(Rectangle.Inflate(r, -3, -3), d - 5);
        using var line = new Pen(Color.FromArgb(70, 8, 42, 71), 1);
        g.DrawPath(line, inner);
        var clip = g.Save();
        g.SetClip(inner, CombineMode.Intersect);
        using var gloss = new LinearGradientBrush(r, Color.FromArgb(58, 255, 255, 255), Color.Transparent, 90f);
        g.FillEllipse(gloss, r.X - r.Width / 4, r.Y - r.Height * 2 / 3, r.Width * 3 / 2, r.Height * 11 / 10);
        using var shine = new SolidBrush(Color.FromArgb(40, 255, 255, 255));
        g.FillEllipse(shine, r.X + 6, r.Y + 5, r.Width / 3, 4);
        g.Restore(clip);
        using var light = new Pen(Color.FromArgb(64, 230, 255, 255));
        g.DrawPath(light, inner);
    }

    static void Caption(Graphics g, string text, Rectangle bounds, float size, Color color, bool center = false, bool bold = true)
    {
        using var f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        var flags = TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
        TextRenderer.DrawText(g, text, f, bounds, Color.FromArgb(8, 35, 60), flags);
        bounds.Offset(0, -1);
        TextRenderer.DrawText(g, text, f, bounds, color, flags);
    }

    internal class Tile : Button
    {
        internal bool Selected, Green, Dashed, Compact, Preview, Shelf;
        internal PanelButton? ActionItem;
        internal Bitmap? Artwork;
        bool hot, pressed;
        public Tile()
        {
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot = pressed = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            var surface = Parent as Surface ?? Parent?.Parent as Surface;
            if (surface != null)
            {
                var state = g.Save();
                var location = surface.PointToClient(PointToScreen(Point.Empty));
                g.TranslateTransform(-location.X, -location.Y);
                InvokePaintBackground(surface, e);
                g.Restore(state);
            }
            else g.Clear(Panel);
            if (Width < 10 || Height < 10) return;
            float s = DeviceDpi / 96f;
            if (pressed) g.TranslateTransform(0, 2);
            if (Preview && ActionItem != null)
            {
                Frame(g, new Rectangle(0, 0, Height, Height), 16);
                DrawIcon(g, new Rectangle(7, 7, Height - 14, Height - 14), ActionItem, Artwork);
                Caption(g, Text, new Rectangle(Height + 5, 0, Width - Height - 6, Height), 18 * s, Ice);
                return;
            }
            if (Dashed && !hot)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var outline = Round(Rectangle.Inflate(r, -5, -5), 26);
                using var pen = new Pen(Color.FromArgb(185, 182, 228, 247), 2) { DashStyle = DashStyle.Dash };
                g.DrawPath(pen, outline);
            }
            else Frame(g, r, Compact ? 16 : 30, Selected || hot && Enabled, Green, !Enabled);
            var c = Enabled ? Ice : Color.FromArgb(166, 195, 211);
            if (Shelf && Height >= 55 * s)
            {
                int icon = Height / 2;
                DrawIcon(g, new Rectangle((Width - icon) / 2, 6, icon, icon), ActionItem, Artwork);
                Caption(g, Text, new Rectangle(4, Height / 2, Width - 8, Height / 2 - 2), 14 * s, Ice, true, false);
            }
            else if (!Compact)
            {
                int side = Height * 48 / 100;
                var area = new Rectangle((Width - side) / 2, Height * 13 / 100, side, side);
                if (Dashed) Caption(g, "+", new Rectangle(0, 0, Width, Height * 65 / 100), side * .97f, Aqua, true);
                else DrawIcon(g, area, ActionItem, Artwork);
                using var label = new Font("Segoe UI", Math.Min(14 * s, Height * .133f), FontStyle.Regular, GraphicsUnit.Pixel);
                TextRenderer.DrawText(g, Text, label, new Rectangle(9, Height * 54 / 100, Width - 18, Height * 39 / 100), c,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
            else
            {
                var text = Rectangle.Inflate(r, -5, 0);
                if (ActionItem != null)
                {
                    int side = Math.Min(Height - 14, (int)(32 * s));
                    DrawIcon(g, new(10, (Height - side) / 2, side, side), ActionItem, Artwork);
                    text.X += side + 4; text.Width -= side + 4;
                }
                Caption(g, Text, text, (Green ? 16 : Height >= 40 * s && Width > 150 * s ? 15 : 13) * s, c, true, Green || Selected);
            }
            if (!Enabled)
            {
                using var fade = new SolidBrush(Color.FromArgb(62, 7, 28, 49));
                using var outline = Round(Rectangle.Inflate(r, -3, -3), Compact ? 16 : 30);
                g.FillPath(fade, outline);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(r, -7, -7), Ice, Deep);
        }
    }

    static void DrawIcon(Graphics g, Rectangle r, PanelButton? b, Bitmap? bitmap)
    {
        if (bitmap != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(bitmap, r); return; }
        if (b == null || r.Height < 5) return;
        if (b.Icon == "record")
        {
            using var red = new LinearGradientBrush(r, Color.Salmon, Color.Firebrick, 90f);
            using var rim = new Pen(Color.Tomato, Math.Max(2, r.Width / 14));
            g.DrawEllipse(rim, Rectangle.Inflate(r, -2, -2));
            g.FillEllipse(red, Rectangle.Inflate(r, -r.Width / 6, -r.Width / 6));
            return;
        }
        string glyph = b.Icon switch
        {
            "minus" => "\uE993",
            "plus" => "\uE995",
            "speaker" => "\uE74F",
            "mic" => "\uE720",
            "camera" => "\uE722",
            "record" => "\uE7C8",
            "folder" => "\uE8A7",
            "globe" => "\uE774",
            "bolt" => "\uE945",
            "layers" => "\uE81E",
            "headphones" => "\uE7F6",
            "hangup" => "\uE778",
            "star" => "\uE735",
            "play" => "\uE768",
            "pause" => "\uE769",
            "back" => "\uE892",
            "next" => "\uE893",
            "discord" => "\uE8BD",
            "spotify" => "\uE8D6",
            _ => "\uECAA"
        };
        using var font = new Font("Segoe MDL2 Assets", r.Height * .87f, GraphicsUnit.Pixel);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine;
        r.Offset(1, 2);
        TextRenderer.DrawText(g, glyph, font, r, Deep, flags);
        r.Offset(-1, -2);
        TextRenderer.DrawText(g, glyph, font, r, b.Icon == "record" ? Color.Salmon : Ice, flags);
    }

    // Se reutiliza en las superficies del editor y en las páginas de configuración.
    internal static void Currents(Graphics graphics, Rectangle bounds, float phase)
    {
        if (bounds.Width < 40 || bounds.Height < 40) return;
        using var current = new Pen(Color.FromArgb(38, 137, 238, 255), 1.4f);
        using var glow = new Pen(Color.FromArgb(12, 123, 239, 255), 5f);
        for (int i = 0; i < 3; i++)
        {
            float y = bounds.Height * (.56f + i * .11f) + 9f * MathF.Sin(phase + i);
            var start = new PointF(-8, y);
            var first = new PointF(bounds.Width * .32f, y + 40);
            var second = new PointF(bounds.Width * .7f, y - 38);
            var end = new PointF(bounds.Width + 8, y - 6);
            graphics.DrawBezier(glow, start, first, second, end);
            graphics.DrawBezier(current, start, first, second, end);
        }
        using var edge = new Pen(Color.FromArgb(46, 180, 247, 255));
        using var fill = new SolidBrush(Color.FromArgb(16, 168, 248, 255));
        for (int i = 0; i < 6; i++)
        {
            float x = bounds.Width * (.12f + i * .145f) + 6f * MathF.Sin(phase + i);
            float progress = (phase / (2 * MathF.PI) + i * .173f) % 1f;
            float y = (1 - progress) * (bounds.Height + 14) - 8;
            float size = 5 + 4 * (i % 3);
            graphics.FillEllipse(fill, x, y, size, size);
            graphics.DrawEllipse(edge, x, y, size, size);
        }
    }

    internal static float MotionPhase => (Environment.TickCount64 % 18_000) * (2f * MathF.PI / 18_000);

    internal sealed class Flow : FlowLayoutPanel
    {
        public Flow() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientSize.Width < 2 || ClientSize.Height < 2) return;
            using var fill = new LinearGradientBrush(ClientRectangle, Panel, Deep, 75f);
            e.Graphics.FillRectangle(fill, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Currents(e.Graphics, ClientRectangle, 0f);
        }
    }

    internal sealed class Surface : Panel
    {
        internal string Title = "";
        internal bool Header, Capsule, Grid;
        internal Bitmap? Mascot;
        internal SystemState? Metrics;
        internal bool Linked;
        internal Rectangle FirstSlot;
        internal int SlotGap;
        public Surface() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Width < 20 || Height < 20) return;
            var g = e.Graphics;
            float s = DeviceDpi / 96f;
            int U(int v) => (int)(s * v);
            using var backdrop = new SolidBrush(Deep);
            g.FillRectangle(backdrop, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var r = Rectangle.Inflate(ClientRectangle, -2, -2);
            using var edge = Round(r, 24);
            using var fill = new LinearGradientBrush(r, Color.FromArgb(34, 102, 146), Color.FromArgb(12, 53, 92), 70f);
            g.FillPath(fill, edge);
            var clip = g.Save();
            g.SetClip(edge, CombineMode.Intersect);
            using var halo = new SolidBrush(Color.FromArgb(10, 160, 245, 255));
            g.FillEllipse(halo, -Width / 3, Height / 3, Width, Height);
            g.FillEllipse(halo, Width * 2 / 3, -Height / 2, Width, Height);
            Currents(g, r, Header && SystemInformation.IsMenuAnimationEnabled ? MotionPhase : 0f);
            var h = Header ? Height : U(37);
            using var reflection = new LinearGradientBrush(new Rectangle(0, 0, Width, h), Color.FromArgb(115, 185, 235, 255), Color.FromArgb(12, 166, 238, 255), 90f);
            g.FillRectangle(reflection, 0, 0, Width, h);
            using var line = new Pen(Color.FromArgb(130, 175, 237, 255));
            g.DrawLine(line, 0, h - 1, Width, h - 1);
            if (Header)
            {
                var face = new Rectangle(U(19), U(8), U(64), U(64));
                var state = g.Save();
                using var circle = Round(face, face.Width);
                g.FillPath(Brushes.LightSkyBlue, circle);
                g.SetClip(circle, CombineMode.Intersect);
                g.DrawImage(Mascot!, face, new Rectangle(160, 5, 272, 272), GraphicsUnit.Pixel);
                g.Restore(state);
                g.DrawPath(Pens.LightCyan, circle);
                Caption(g, "STREAM DECK", new(U(94), U(7), U(195), U(40)), 25 * s, Ice);
                var v = typeof(EditorForm).Assembly.GetName().Version!;
                Caption(g, v.ToString(v.Build == 0 ? 2 : 3), new(U(282), U(7), U(74), U(40)), 24 * s, Aqua, false, false);
                Caption(g, Linked ? "●  USB conectado" : "○  USB sin conexión", new(U(96), U(43), U(225), U(24)), 14 * s, Linked ? Color.Aquamarine : Ice);
            }
            else
            {
                string mark = Capsule ? "\uE77B" : Grid ? "\uE80A" : Title.StartsWith("Inspector") ? "\uE713" : "\uE81E";
                using var symbol = new Font("Segoe MDL2 Assets", 17 * s, GraphicsUnit.Pixel);
                TextRenderer.DrawText(g, mark, symbol, new Rectangle(U(12), 0, U(28), h), Ice, TextFormatFlags.PreserveGraphicsTranslateTransform | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                Caption(g, Title, new(U(42), 0, Width - U(48), h), 16 * s, Ice);
            }
            if (Grid)
            {
                using var grid = new Pen(Color.FromArgb(9, 216, 255, 255));
                using var slotFill = new SolidBrush(Color.FromArgb(36, 0, 33, 61));
                using var slotEdge = new Pen(Color.FromArgb(46, 157, 215, 244));
                for (int i = 0; i < 12 && FirstSlot.Width > 10; i++)
                {
                    var slot = Rectangle.Inflate(FirstSlot, -4, -4);
                    slot.Offset(i % 4 * (FirstSlot.Width + SlotGap), i / 4 * (FirstSlot.Height + SlotGap));
                    using var path = Round(slot, 25);
                    g.FillPath(slotFill, path);
                    g.DrawPath(slotEdge, path);
                }
                for (int x = Width / 2; x < Width; x += U(52)) { g.DrawLine(grid, x, h, x, Height); g.DrawLine(grid, Width - x, h, Width - x, Height); }
                for (int y = h; y < Height; y += U(52)) g.DrawLine(grid, 0, y, Width, y);
            }
            if (Capsule && Mascot is { } nozomi)
            {
                int top = U(74), bottom = Height - U(172), ch = bottom - top, cw = Math.Min(Width - U(42), ch * 54 / 100), x = (Width - cw) / 2;
                if (ch > 40 && e.ClipRectangle.Top <= bottom + U(36))
                {
                    var tube = new Rectangle(x, top, cw, ch);
                    using var glass = new LinearGradientBrush(tube, Deep, Ice, 0f)
                    {
                        InterpolationColors = new ColorBlend { Colors = [Deep, Color.LightSkyBlue, Color.SteelBlue, Color.FromArgb(117, 212, 228), Color.SteelBlue, Color.LightBlue, Deep], Positions = [0, .045f, .16f, .53f, .87f, .96f, 1] }
                    };
                    g.FillRectangle(glass, tube);
                    using var metal = new LinearGradientBrush(new Rectangle(x - U(18), 0, cw + U(36), Height), Deep, Ice, 0f)
                    {
                        InterpolationColors = new ColorBlend
                        {
                            Colors = [Deep, Color.LightSkyBlue, Deep, Color.SteelBlue, Color.LightCyan, Color.SteelBlue, Deep, Color.LightSkyBlue, Deep],
                            Positions = [0, .055f, .11f, .32f, .5f, .68f, .89f, .945f, 1]
                        }
                    };
                    foreach (int y in new[] { bottom, top })
                    {
                        var cap = new Rectangle(x - U(15), y == top ? U(38) : y, cw + U(30), U(36));
                        g.FillRectangle(metal, cap);
                        g.FillEllipse(metal, cap.X, y - U(18), cap.Width, U(36));
                        g.DrawEllipse(line, cap.X, y - U(18), cap.Width, U(36));
                        for (int i = 6; i >= 0; i--)
                        {
                            using var glow = new Pen(Color.FromArgb(26 + i * 4, 95, 237, 255), i * 4 + 1);
                            g.DrawEllipse(glow, x, y - U(12), cw, U(24));
                        }
                        g.FillEllipse(glass, x, y - U(13), cw, U(26));
                        g.DrawEllipse(Pens.White, x, y - U(13), cw, U(26));
                        g.FillEllipse(Brushes.Turquoise, x + U(12), y - U(7), cw - U(24), U(14));
                        g.DrawEllipse(Pens.White, x + U(12), y - U(7), cw - U(24), U(14));
                        g.FillEllipse(Brushes.LightCyan, x + U(28), y - U(5), cw - U(56), U(10));
                    }
                    using var arc = new Pen(Color.FromArgb(166, 96, 243, 255), 1.5f);
                    foreach (int level in new[] { 3, 6 })
                    {
                        int z = top + ch * level / 10;
                        g.DrawEllipse(arc, x - U(21), z, cw + U(42), U(43));
                        using var dim = new Pen(Color.FromArgb(48, 80, 241, 252), 5);
                        g.DrawEllipse(dim, x - U(21), z, cw + U(42), U(43));
                    }
                    int w = Math.Min(cw, (ch - 6) * nozomi.Width / nozomi.Height), height = w * nozomi.Height / nozomi.Width;
                    g.DrawImage(nozomi, (Width - w) / 2, bottom - height, w, height);
                    for (int i = 0; i < 10; i++)
                    {
                        int px = i % 2 == 0 ? x + cw / 9 : x + cw * 8 / 10, py = top + ch * (i + 1) / 12;
                        int d = U(4 + i % 3 * 3);
                        g.FillEllipse(halo, px, py, d, d);
                        g.DrawEllipse(line, px, py, d, d);
                        g.FillEllipse(Brushes.White, px + 1, py + 1, 2, 2);
                    }
                }
                (string name, int? value)[] values = [("CPU", Metrics?.Cpu), ("RAM", Metrics?.Ram), ("Disco", Metrics?.Disk), ("GPU", Metrics?.Gpu)];
                for (int i = 0; i < 4; i++)
                {
                    int y = Height - U(132 - i * 29);
                    var (name, value) = values[i];
                    Caption(g, name, new(U(12), y, U(54), U(25)), 13 * s, Ice);
                    Caption(g, value == null ? "—" : value + " %", new(Width - U(65), y, U(58), U(25)), 13 * s, Ice, true);
                    var bar = new Rectangle(U(68), y + U(10), Width - U(136), U(7));
                    g.FillRectangle(Brushes.MidnightBlue, bar);
                    if (value != null) g.FillRectangle(Brushes.Turquoise, bar.X, bar.Y, bar.Width * Math.Clamp(value.Value, 0, 100) / 100, bar.Height);
                }
            }
            g.Restore(clip);
            using var chrome = new Pen(Color.FromArgb(155, 211, 229), 1.5f);
            g.DrawPath(chrome, edge);
            using var inner = Round(Rectangle.Inflate(r, -3, -3), 19);
            g.DrawPath(line, inner);
        }
    }
}