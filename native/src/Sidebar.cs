using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Page thumbnails beside the page. Scrolling here leaves the page alone; only a click moves it.
public class Sidebar : Control
{
    const int CacheLimit = 80;
    readonly PageView view;
    readonly Dictionary<int, Bitmap> thumbs = new Dictionary<int, Bitmap>();
    readonly Timer draw = new Timer { Interval = 10 }; // one thumbnail per tick keeps scrolling smooth
    int generation = -1, count, current = -1, scroll, hover = -1;
    int grab = -1; // where the scroll handle was taken hold of
    List<OutlineItem> outline = new List<OutlineItem>();
    bool contents; // showing the table of contents instead of thumbnails
    int outlineScroll;
    readonly ToolTip tip = new ToolTip();

    int Head { get { return outline.Count > 0 ? Theme.S(34) : 0; } }
    int Row { get { return Theme.S(28); } }
    public int OutlineCount { get { return outline.Count; } }
    int OutlineMax { get { return Math.Max(0, outline.Count * Row + Theme.S(8) - (Height - Head)); } }
    int RowAt(int y)
    {
        int i = (y - Head + outlineScroll - Theme.S(4)) / Row;
        return y >= Head && i >= 0 && i < outline.Count ? i : -1;
    }

    public void ShowContents(bool on)
    {
        contents = on && outline.Count > 0;
        hover = -1;
        Invalidate();
    }

    public void PickContents(int i)
    {
        if (i >= 0 && i < outline.Count && outline[i].Page >= 0) view.Jump(outline[i].Page);
    }

    public Sidebar(PageView view)
    {
        this.view = view;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = false;
        BackColor = Theme.Canvas;
        Width = Theme.S(156);
        draw.Tick += (s, e) => DrawNext();
    }

    int Item { get { return Theme.S(176); } }
    int Box { get { return Theme.S(144); } }
    public int ScrollOffset { get { return scroll; } }
    int MaxScroll { get { return Math.Max(0, count * Item + Theme.S(8) - (Height - Head)); } }
    Rectangle Cell(int i) { return new Rectangle(0, Head + Theme.S(8) + i * Item - scroll, Width - 1, Item); }
    int PageAt(int y)
    {
        int i = (y - Head + scroll - Theme.S(8)) / Item;
        return y >= Head && i >= 0 && i < count ? i : -1;
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && view.Document != IntPtr.Zero) Sync();
    }

    // Follows the page view: a new document starts over, a new current page is brought into sight.
    public void Sync()
    {
        if (!Visible) return;
        bool fresh = view.Generation != generation;
        if (fresh)
        {
            Forget();
            generation = view.Generation;
            count = view.PageCount;
            scroll = outlineScroll = 0;
            current = -1;
            outline = view.Document == IntPtr.Zero ? new List<OutlineItem>() : OutlineItem.Read(view.Document);
            contents = contents && outline.Count > 0;
        }
        int page = count > 0 ? view.CurrentPage : -1;
        if (page != current)
        {
            current = page;
            Reveal(page);
        }
        Invalidate();
    }

    void Reveal(int i)
    {
        if (i < 0) return;
        int top = Theme.S(8) + i * Item;
        if (top < scroll) scroll = top - Theme.S(8);
        else if (top + Item > scroll + Height - Head) scroll = top + Item - (Height - Head);
        scroll = Math.Max(0, Math.Min(scroll, MaxScroll));
    }

    public void ScrollBy(int dy)
    {
        if (contents) outlineScroll = Math.Max(0, Math.Min(outlineScroll + dy, OutlineMax));
        else scroll = Math.Max(0, Math.Min(scroll + dy, MaxScroll));
        Invalidate();
    }

    public void Pick(int i)
    {
        if (i >= 0 && i < count) view.GoToPage(i);
    }

    void Forget()
    {
        draw.Stop();
        foreach (var b in thumbs.Values) b.Dispose();
        thumbs.Clear();
    }

    void DrawNext()
    {
        if (!Visible || contents || view.Generation != generation || view.Document == IntPtr.Zero) { draw.Stop(); return; }
        for (int i = Math.Max(0, PageAt(Head)); i < count && Cell(i).Top < Height; i++)
        {
            if (thumbs.ContainsKey(i)) continue;
            if (thumbs.Count >= CacheLimit) { foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear(); }
            thumbs[i] = Render(view.Document, i);
            Invalidate(Cell(i));
            return;
        }
        draw.Stop();
    }

    Bitmap Render(IntPtr doc, int index)
    {
        double pw, ph;
        Native.FPDF_GetPageSizeByIndex(doc, index, out pw, out ph);
        double scale = Math.Min(Theme.S(120) / Math.Max(1, pw), Box / Math.Max(1, ph));
        int w = Math.Max(1, (int)(pw * scale)), h = Math.Max(1, (int)(ph * scale));
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        IntPtr target = Native.FPDFBitmap_CreateEx(w, h, 4, data.Scan0, data.Stride);
        Native.FPDFBitmap_FillRect(target, 0, 0, w, h, 0xFFFFFFFF);
        IntPtr page = Pdf.Shown(doc, index);
        if (page != IntPtr.Zero)
        {
            Native.FPDF_RenderPageBitmap(target, page, 0, 0, w, h, 0, 1);
            Native.FPDF_ClosePage(page);
        }
        Native.FPDFBitmap_Destroy(target);
        bitmap.UnlockBits(data);
        return bitmap;
    }

    Rectangle Handle_
    {
        get
        {
            if (MaxScroll == 0) return Rectangle.Empty;
            int h = Math.Max(Theme.S(30), (int)((long)Height * Height / (count * Item)));
            return new Rectangle(Width - Theme.S(9), (int)((long)(Height - h) * scroll / MaxScroll), Theme.S(6), h);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Canvas);
        using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        if (view.Generation != generation) return;
        if (contents) { PaintContents(g); PaintHead(g); return; }
        bool missing = false;
        for (int i = Math.Max(0, PageAt(Head)); i < count; i++)
        {
            var cell = Cell(i);
            if (cell.Top >= Height) break;
            var frame = new Rectangle((Width - Theme.S(120)) / 2, cell.Y + Theme.S(6), Theme.S(120), Box);
            Bitmap thumb;
            if (thumbs.TryGetValue(i, out thumb))
                frame = new Rectangle((Width - thumb.Width) / 2, frame.Y + (Box - thumb.Height) / 2, thumb.Width, thumb.Height);
            else missing = true;
            if (i == current || i == hover)
                using (var pen = new Pen(i == current ? Theme.Accent : Theme.Muted, Theme.S(i == current ? 3 : 1)))
                    g.DrawRectangle(pen, Rectangle.Inflate(frame, Theme.S(3), Theme.S(3)));
            if (thumb != null) g.DrawImageUnscaled(thumb, frame.Location);
            else
                using (var brush = new SolidBrush(Theme.Hover)) g.FillRectangle(brush, frame);
            TextRenderer.DrawText(g, (i + 1).ToString(), Theme.Ui, new Rectangle(0, cell.Y + Box + Theme.S(10), Width, Theme.S(20)),
                i == current ? Theme.Text : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        PaintHead(g);
        var handle = Handle_;
        if (!handle.IsEmpty)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Round(handle, Theme.S(3)))
            using (var brush = new SolidBrush(Theme.Pressed))
                g.FillPath(brush, path);
        }
        if (missing) draw.Start();
    }

    void PaintHead(Graphics g)
    {
        if (Head == 0) return;
        using (var back = new SolidBrush(Theme.Canvas)) g.FillRectangle(back, 0, 0, Width - 1, Head);
        string[] names = { L.T("หน้า", "Pages"), L.T("สารบัญ", "Contents") };
        for (int i = 0; i < 2; i++)
        {
            var box = new Rectangle(i * (Width - 1) / 2, 0, (Width - 1) / 2, Head);
            bool on = contents == (i == 1);
            TextRenderer.DrawText(g, names[i], Theme.Ui, box, on ? Theme.Text : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (on) using (var brush = new SolidBrush(Theme.Accent)) g.FillRectangle(brush, box.X + Theme.S(14), box.Bottom - Theme.S(3), box.Width - Theme.S(28), Theme.S(2));
        }
    }

    void PaintContents(Graphics g)
    {
        for (int i = 0; i < outline.Count; i++)
        {
            var row = new Rectangle(Theme.S(4), Head + Theme.S(4) + i * Row - outlineScroll, Width - Theme.S(12), Row);
            if (row.Bottom < Head) continue;
            if (row.Top > Height) break;
            if (i == hover) using (var brush = new SolidBrush(Theme.Hover)) g.FillRectangle(brush, row);
            int indent = Theme.S(6) + Math.Min(outline[i].Level, 4) * Theme.S(12);
            TextRenderer.DrawText(g, outline[i].Title, Theme.Ui, new Rectangle(row.X + indent, row.Y, row.Width - indent, row.Height),
                outline[i].Page == current ? Theme.Accent : outline[i].Page < 0 ? Theme.Muted : Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // the wheel goes to whatever has focus on some PCs, so hold it only while the pointer is here
    protected override void OnMouseEnter(EventArgs e)
    {
        var form = FindForm();
        if (form != null && !(form.ActiveControl is TextBoxBase)) Focus();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = -1;
        if (Focused) view.Focus();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        ScrollBy(-e.Delta * Item / 240);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (e.Y < Head) { ShowContents(e.X >= Width / 2); return; }
        if (contents) { PickContents(RowAt(e.Y)); return; }
        var handle = Handle_;
        if (!handle.IsEmpty && e.X >= handle.X - Theme.S(4))
        {
            if (e.Y < handle.Top || e.Y >= handle.Bottom) ScrollBy(e.Y < handle.Top ? -Height : Height);
            else grab = e.Y - handle.Y;
        }
        else Pick(PageAt(e.Y));
    }

    protected override void OnMouseUp(MouseEventArgs e) { grab = -1; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (grab >= 0)
        {
            var handle = Handle_;
            if (Height > handle.Height) ScrollBy((int)((long)(e.Y - grab) * MaxScroll / (Height - handle.Height)) - scroll);
            return;
        }
        int i = contents ? RowAt(e.Y) : PageAt(e.Y);
        if (i == hover) return;
        hover = i;
        tip.SetToolTip(this, contents && i >= 0 ? outline[i].Title : "");
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { Forget(); draw.Dispose(); tip.Dispose(); }
        base.Dispose(disposing);
    }
}
