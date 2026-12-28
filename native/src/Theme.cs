using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(32, 32, 34);
    public static readonly Color Bar = Color.FromArgb(43, 43, 45);
    public static readonly Color Field = Color.FromArgb(55, 55, 58);
    public static readonly Color Hover = Color.FromArgb(58, 58, 62);
    public static readonly Color Pressed = Color.FromArgb(74, 74, 79);
    public static readonly Color Line = Color.FromArgb(62, 62, 66);
    public static readonly Color Text = Color.FromArgb(236, 236, 236);
    public static readonly Color Muted = Color.FromArgb(158, 158, 158);
    public static readonly Color Accent = Color.FromArgb(47, 131, 89);   // main action and selection
    public static readonly Color Draft = Color.FromArgb(242, 193, 78);    // unsaved changes
    public static readonly Color Ready = Color.FromArgb(226, 176, 72);   // set up, not in use
    public static readonly Color Ok = Color.FromArgb(112, 214, 140);      // connected
    public static readonly Color Danger = Color.FromArgb(242, 139, 130);  // removing pages

    public static readonly Color Leaf = Color.FromArgb(127, 201, 138);   // the logo's light green
    public static readonly Color Faded = Color.FromArgb(100, 100, 100);   // disabled
    public static readonly Color DraftBack = Color.FromArgb(62, 55, 28);

    public static float Scale = 1f;
    public static int S(int value) { return (int)Math.Round(value * Scale); }

    public static readonly Font Ui = new Font("Segoe UI", 9.5f);
    public static readonly Font Small = new Font("Segoe UI", 8.25f);
    public static readonly Font Big = new Font("Segoe UI", 17f);
    public static readonly Font Icons = new Font("Segoe MDL2 Assets", 11f);
    public static readonly Font Tiny = new Font("Segoe MDL2 Assets", 7.5f);
    public static readonly Font BigIcon = new Font("Segoe MDL2 Assets", 40f);
    public static readonly Font TileIcon = new Font("Segoe MDL2 Assets", 24f);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void DarkTitleBar(IntPtr handle)
    {
        int on = 1;
        DwmSetWindowAttribute(handle, 20, ref on, 4);
        int caption = Bar.R | Bar.G << 8 | Bar.B << 16; // Windows 11; older versions ignore it
        DwmSetWindowAttribute(handle, 35, ref caption, 4);
    }

    public static ContextMenuStrip Menu()
    {
        return new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false }, ForeColor = Text, Font = Ui, ShowImageMargin = false };
    }

    public static GraphicsPath Round(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

class MenuColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Theme.Bar; } }
    public override Color MenuBorder { get { return Theme.Line; } }
    public override Color MenuItemBorder { get { return Theme.Hover; } }
    public override Color MenuItemSelected { get { return Theme.Hover; } }
}

// Flat rounded button with an optional icon glyph.
class FlatButton : Control
{
    string glyph;
    readonly bool primary;
    bool hover, down;
    public bool Outline; // secondary action on an empty screen
    public bool Dot;     // small green mark: something is connected
    public Color? IconColor;
    public Color? Fill;  // resting background, for cards
    public Color? HoverColor;
    public Font GlyphFont; // smaller marks, for the window buttons
    public bool AlignLeft; // a row in the side panel: icon, then words
    bool tile, compact;
    int full;

    public string Glyph
    {
        set { if (value != glyph) { glyph = value; Invalidate(); } }
    }

    // Icon only, for narrow windows. The tooltip still says what it does.
    public bool Compact
    {
        get { return compact; }
        set
        {
            if (value == compact || glyph.Length == 0 || Text.Length == 0) return;
            if (value) full = Width;
            compact = value;
            Width = value ? Theme.S(34) : full;
            Invalidate();
        }
    }

    // Large square button: icon above the label.
    public FlatButton AsTile(int width, int height)
    {
        tile = true;
        Size = new Size(Theme.S(width), Theme.S(height));
        return this;
    }

    public FlatButton(string glyph, string text, bool primary = false)
    {
        this.glyph = glyph;
        this.primary = primary;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Text = text;
        Font = Theme.Ui;
        Cursor = Cursors.Hand;
        int width = Theme.S(34);
        if (text.Length > 0)
        {
            width = TextRenderer.MeasureText(text, Theme.Ui).Width + Theme.S(18);
            if (glyph.Length > 0) width += Theme.S(22);
        }
        Size = new Size(width, Theme.S(34));
        Margin = new Padding(Theme.S(2), 0, Theme.S(2), 0);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys key) { return key == Keys.Enter || base.IsInputKey(key); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            e.Handled = e.SuppressKeyPress = true;
            OnClick(EventArgs.Empty);
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? Theme.Bar : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color back = !primary ? Fill ?? Color.Transparent : Enabled ? Theme.Accent : Theme.Field; // a disabled button must not look ready
        if (Enabled && down) back = primary ? ControlPaint.Dark(Theme.Accent, 0.05f) : Theme.Pressed;
        else if (Enabled && hover) back = HoverColor ?? (primary ? ControlPaint.Light(Theme.Accent, 0.2f) : Theme.Hover);
        using (var path = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9)))
        using (var brush = new SolidBrush(back))
        {
            e.Graphics.FillPath(brush, path);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Theme.Text, Theme.S(2))) e.Graphics.DrawPath(pen, path);
            else if (Outline)
                using (var pen = new Pen(Theme.Line)) e.Graphics.DrawPath(pen, path);
        }

        Color ink = !Enabled ? Theme.Faded : primary ? Color.White : Theme.Text;
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        if (Dot)
            using (var brush = new SolidBrush(Theme.Ok)) e.Graphics.FillEllipse(brush, Width - Theme.S(11), Theme.S(5), Theme.S(8), Theme.S(8));
        Color icon = Enabled && !primary && IconColor.HasValue ? IconColor.Value : ink;
        if (tile)
        {
            TextRenderer.DrawText(e.Graphics, glyph, Height > Theme.S(70) ? Theme.TileIcon : Theme.Icons, new Rectangle(0, Theme.S(4), Width, Height - Theme.S(24)), icon, flags);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, Height - Theme.S(24), Width, Theme.S(20)), ink, flags);
        }
        else if (Text.Length == 0 || compact)
            TextRenderer.DrawText(e.Graphics, glyph, GlyphFont ?? Theme.Icons, ClientRectangle, ink, flags);
        else if (glyph.Length == 0)
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink, flags);
        else
        {
            int x = AlignLeft ? Theme.S(10) : Theme.S(8);
            var words = AlignLeft ? TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding : flags;
            TextRenderer.DrawText(e.Graphics, glyph, Theme.Icons, new Rectangle(x, 0, Theme.S(20), Height), icon, flags);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(x + Theme.S(AlignLeft ? 30 : 20), 0, Width - x - Theme.S(AlignLeft ? 36 : 26), Height), ink, words);
        }
    }
}

// Rounded dark container around a borderless TextBox.
class Field : Panel
{
    public readonly TextBox Box = new TextBox();

    public Field(int width, string hint)
    {
        DoubleBuffered = true;
        Size = new Size(width, Theme.S(34));
        Margin = new Padding(Theme.S(2), 0, Theme.S(2), 0);
        Box.BorderStyle = BorderStyle.None;
        Box.BackColor = Theme.Field;
        Box.ForeColor = Theme.Text;
        Box.Font = Theme.Ui;
        Box.Width = width - Theme.S(18);
        Box.Location = new Point(Theme.S(9), (Height - Box.PreferredHeight) / 2);
        Controls.Add(Box);
        if (hint.Length > 0) Box.HandleCreated += (s, e) => SendMessage(Box.Handle, 0x1501, (IntPtr)1, hint);
        Box.GotFocus += (s, e) => Invalidate();
        Box.LostFocus += (s, e) => Invalidate();
    }

    public void Narrow(int width)
    {
        Width = width;
        Box.Width = width - Theme.S(18);
        Invalidate();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr w, string l);

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(7)))
        using (var brush = new SolidBrush(Theme.Field))
        using (var pen = new Pen(Box.Focused ? Theme.Accent : Theme.Field))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }
    }
}

// One line of the recent files list: name, and the folder underneath.
class RecentItem : FlatButton
{
    readonly string file;

    public RecentItem(string file, int width) : base("", "")
    {
        this.file = file;
        Size = new Size(width, Theme.S(50));
        Margin = new Padding(0, Theme.S(6), 0, 0);
        Fill = Theme.Bar;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(e.Graphics, "\uE8A5", Theme.Icons, new Point(Theme.S(14), Theme.S(15)), Theme.Leaf, TextFormatFlags.NoPadding);
        int x = Theme.S(46), w = Width - x - Theme.S(12);
        TextRenderer.DrawText(e.Graphics, System.IO.Path.GetFileName(file), Theme.Ui, new Rectangle(x, Theme.S(7), w, Theme.S(19)), Theme.Text, flags);
        TextRenderer.DrawText(e.Graphics, System.IO.Path.GetDirectoryName(file), Theme.Small, new Rectangle(x, Theme.S(27), w, Theme.S(17)), Theme.Muted, flags | TextFormatFlags.PathEllipsis);
    }
}
