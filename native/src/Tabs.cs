using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

// One open file. Its document stays open while another tab is on screen.
public class Tab
{
    public string Path, Password, Stamp;
    public bool Draft;
    public IntPtr Doc;
    public ViewState View;
}

public struct ViewState
{
    public float Zoom;
    public int X, Y;
}

// The open files, one row each: click to switch, x or middle click to close.
public class TabStrip : Control
{
    public IList<Tab> Tabs;
    public int Active;
    public event Action<int> Selected, CloseRequested;
    int hover = -1;
    bool hoverClose;
    readonly ToolTip tip = new ToolTip();

    public TabStrip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bar;
    }

    int Row { get { return Theme.S(36); } }
    // when not all fit, the list starts late enough to include the active file
    int Fit { get { return Math.Max(1, Height / Row); } }
    int First { get { return Math.Max(0, Math.Min(Active - Fit + 1, Tabs.Count - Fit)); } }
    Rectangle Bounds_(int i) { return new Rectangle(0, (i - First) * Row, Width - 1, Row - Theme.S(3)); }
    Rectangle CloseBox(int i)
    {
        var r = Bounds_(i);
        return new Rectangle(r.Right - Theme.S(26), r.Y + (r.Height - Theme.S(20)) / 2, Theme.S(20), Theme.S(20));
    }

    int TabAt(Point p)
    {
        for (int i = Tabs == null ? 0 : First; Tabs != null && i < Math.Min(Tabs.Count, First + Fit); i++)
            if (Bounds_(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bar);
        if (Tabs == null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        for (int i = First; i < Math.Min(Tabs.Count, First + Fit); i++)
        {
            var r = Bounds_(i);
            bool on = i == Active;
            if (on || i == hover)
                using (var path = Theme.Round(r, Theme.S(8)))
                using (var brush = new SolidBrush(on ? Theme.Field : Theme.Hover))
                using (var pen = new Pen(on ? Theme.Line : Theme.Hover))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }
            TextRenderer.DrawText(g, "\uE8A5", Theme.Icons, new Rectangle(r.X + Theme.S(10), r.Y, Theme.S(20), r.Height), Theme.Leaf, center);
            bool close = on || i == hover;
            var text = new Rectangle(r.X + Theme.S(36), r.Y, r.Width - Theme.S(close ? 64 : 42), r.Height);
            TextRenderer.DrawText(g, System.IO.Path.GetFileName(Tabs[i].Path), Theme.Ui, text, on ? Theme.Text : Theme.Muted, flags);
            if (!close) continue;
            var box = CloseBox(i);
            if (i == hover && hoverClose)
                using (var path = Theme.Round(box, Theme.S(5)))
                using (var brush = new SolidBrush(Theme.Pressed))
                    g.FillPath(brush, path);
            TextRenderer.DrawText(g, "\uE711", Theme.Tiny, box, Theme.Muted, center);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = TabAt(e.Location);
        bool close = i >= 0 && CloseBox(i).Contains(e.Location);
        if (i == hover && close == hoverClose) return;
        if (i != hover) tip.SetToolTip(this, i >= 0 ? Tabs[i].Path : "");
        hover = i;
        hoverClose = close;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Tabs == null || Tabs.Count < 2) return;
        Selected(Math.Max(0, Math.Min(Tabs.Count - 1, Active + (e.Delta < 0 ? 1 : -1))));
    }

    protected override void OnMouseEnter(EventArgs e) { Focus(); }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Tabs == null) return;
        int i = TabAt(e.Location);
        if (i < 0) return;
        if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Left && CloseBox(i).Contains(e.Location))
        {
            hover = -1;
            CloseRequested(i);
        }
        else if (e.Button == MouseButtons.Left) Selected(i);
    }
}
