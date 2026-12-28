using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The SilDF mark: a basil leaf keeping the place in a document. Drawn on a 100 x 100 grid,
// so the window icon (app.ico) and the welcome screen come from the same shapes.
public static class Brand
{
    public const string Name = "SilDF";

    public static void Draw(Graphics g, float x, float y, float size)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 100f, size / 100f);
        bool small = size <= 24; // text lines only blur at taskbar sizes

        using (var back = Gradient("#1E6B47", "#0E3B2C", 0, 0, 100, 100))
        using (var path = Theme.Round(new Rectangle(0, 0, 100, 100), 22))
            g.FillPath(back, path);
        using (var shade = Solid("#08251B"))
        using (var path = Theme.Round(new Rectangle(24, 19, 54, 72), 7))
            g.FillPath(shade, path);
        using (var paper = Solid("#FAFCF8"))
        using (var path = Theme.Round(new Rectangle(20, 15, 54, 72), 7))
            g.FillPath(paper, path);
        if (!small)
            using (var line = Stroke("#B9CFC0", 4.5f))
            {
                g.DrawLine(line, 30, 48, 45, 48);
                g.DrawLine(line, 30, 61, 43, 61);
                g.DrawLine(line, 30, 74, 52, 74);
            }

        g.TranslateTransform(56, 72);
        g.RotateTransform(17);
        g.ScaleTransform(0.78f, 0.78f);
        g.TranslateTransform(-47, -88);
        using (var left = new GraphicsPath())
        using (var right = new GraphicsPath())
        using (var dark = Solid("#1E6B47"))
        using (var light = Gradient("#9FD88A", "#3E9F68", 80, 15, 45, 90))
        using (var rib = Stroke("#FAFCF8", small ? 6f : 3.4f))
        {
            left.AddBezier(47, 88, 17, 82, 9, 36, 63, 9);
            left.AddBezier(63, 9, 50, 34, 45, 60, 47, 88);
            right.AddBezier(47, 88, 45, 60, 50, 34, 63, 9);
            right.AddBezier(63, 9, 93, 36, 90, 80, 47, 88);
            g.FillPath(dark, left);
            g.FillPath(light, right);
            g.DrawBezier(rib, 45, 93, 45, 62, 50, 40, 59, 19);
        }
        g.Restore(state);
    }

    public static Bitmap Image(int size)
    {
        var image = new Bitmap(size, size);
        using (var g = Graphics.FromImage(image)) Draw(g, 0, 0, size);
        return image;
    }

    static SolidBrush Solid(string colour) { return new SolidBrush(ColorTranslator.FromHtml(colour)); }
    static LinearGradientBrush Gradient(string from, string to, float x1, float y1, float x2, float y2)
    {
        return new LinearGradientBrush(new PointF(x1, y1), new PointF(x2, y2), ColorTranslator.FromHtml(from), ColorTranslator.FromHtml(to)) { WrapMode = WrapMode.TileFlipXY };
    }
    static Pen Stroke(string colour, float width)
    {
        return new Pen(ColorTranslator.FromHtml(colour), width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    }
}

// Logo, name and what it is for, at the top of the welcome screen.
class BrandHeader : Control
{
    static readonly Font Word = new Font("Georgia", 24f, FontStyle.Bold);

    public BrandHeader(int width)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(width, Theme.S(72));
        Margin = new Padding(0, 0, 0, Theme.S(24));
        BackColor = Theme.Canvas;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        Brand.Draw(e.Graphics, 0, 0, Height);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int x = Height + Theme.S(18);
        TextRenderer.DrawText(e.Graphics, "Sil", Word, new Point(x, Theme.S(5)), Theme.Text, flags);
        int sil = TextRenderer.MeasureText(e.Graphics, "Sil", Word, Size.Empty, flags).Width;
        TextRenderer.DrawText(e.Graphics, "DF", Word, new Point(x + sil, Theme.S(5)), Theme.Leaf, flags);
        TextRenderer.DrawText(e.Graphics, L.T("อ่านไว ต้นฉบับไม่ถูกแตะ", "Fast. Your original is never touched."), Theme.Ui, new Point(x + Theme.S(2), Theme.S(47)), Theme.Muted, flags);
    }
}
