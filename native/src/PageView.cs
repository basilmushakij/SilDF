using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Windows.Forms;

// Scrolling page surface. Only the tiles on screen are rendered; the cache is capped by size.
public partial class PageView : Control
{
    const int Tile = 512;
    const long CacheLimit = 32L * 1024 * 1024;

    IntPtr doc;
    // Closing a page throws away its decoded images, so the last two stay open.
    readonly List<KeyValuePair<int, IntPtr>> pages = new List<KeyValuePair<int, IntPtr>>();
    SizeF[] sizes = new SizeF[0];
    Rectangle[] boxes = new Rectangle[0]; // page positions in document pixels
    Size content;
    int scrollX, scrollY;
    float zoom = 1f;
    float dpi = 96f / 72f;

    readonly Dictionary<long, Bitmap> cache = new Dictionary<long, Bitmap>();
    readonly LinkedList<long> order = new LinkedList<long>(); // oldest first
    long cacheBytes;

    bool night;
    static readonly ImageAttributes Dim = MakeDim();

    // Turns white paper dark and black ink light, a little short of either end.
    static ImageAttributes MakeDim()
    {
        var matrix = new ColorMatrix(new[] {
            new float[] { -0.74f, 0, 0, 0, 0 }, new float[] { 0, -0.74f, 0, 0, 0 }, new float[] { 0, 0, -0.74f, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 }, new float[] { 0.86f, 0.86f, 0.86f, 0, 1 } });
        var attributes = new ImageAttributes();
        attributes.SetColorMatrix(matrix);
        return attributes;
    }

    public bool Night
    {
        get { return night; }
        set { night = value; Invalidate(); }
    }

    int dragAxis; // 0 none, 1 vertical, 2 horizontal
    int dragOffset;

    public event EventHandler ViewChanged;
    readonly Timer ahead = new Timer { Interval = 15 };

    public PageView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Canvas;
        ahead.Tick += (s, e) => RenderAhead();
        counter.Tick += (s, e) => CountMore();
        toastTimer.Tick += (s, e) => { toastTimer.Stop(); toast = null; Invalidate(); };
    }

    public int PageCount { get { return sizes.Length; } }
    public float Zoom { get { return zoom; } }
    public int CachedTiles { get { return cache.Count; } }
    int Gap { get { return Theme.S(14); } }

    public int CurrentPage
    {
        get
        {
            int line = scrollY + ClientSize.Height / 3;
            for (int i = 0; i < boxes.Length; i++)
                if (boxes[i].Bottom + Gap > line) return i;
            return Math.Max(0, boxes.Length - 1);
        }
    }

    // Swaps in a new version of the same file, keeping zoom and position.
    public void ReloadDocument(IntPtr document)
    {
        int x = scrollX, y = scrollY;
        SetDocument(document);
        scrollX = x;
        scrollY = y;
        Changed();
    }

    IntPtr Page(int index)
    {
        for (int k = 0; k < pages.Count; k++)
            if (pages[k].Key == index)
            {
                var hit = pages[k];
                pages.RemoveAt(k);
                pages.Add(hit);
                return hit.Value;
            }
        if (pages.Count >= 2)
        {
            Native.FPDF_ClosePage(pages[0].Value);
            pages.RemoveAt(0);
        }
        IntPtr page = Pdf.Shown(doc, index);
        pages.Add(new KeyValuePair<int, IntPtr>(index, page));
        return page;
    }

    // Must run while the document is still open.
    void ReleasePages()
    {
        foreach (var page in pages) Native.FPDF_ClosePage(page.Value);
        pages.Clear();
    }

    public ViewState State { get { return new ViewState { Zoom = zoom, X = scrollX, Y = scrollY }; } }

    // Shows a document where it was left.
    public void Restore(IntPtr document, ViewState state)
    {
        zoom = state.Zoom;
        fitted = false;
        SetDocument(document);
        scrollX = state.X;
        scrollY = state.Y;
        Changed();
    }

    public IntPtr Document { get { return doc; } }
    public int Generation; // changes whenever another document (or a new copy of it) is shown

    public void SetDocument(IntPtr document)
    {
        Generation++;
        CloseText();
        ClearSelection();
        ReleasePages();
        doc = document;
        using (var g = CreateGraphics()) dpi = g.DpiX / 72f;
        sizes = new SizeF[Native.FPDF_GetPageCount(doc)];
        for (int i = 0; i < sizes.Length; i++)
        {
            double w, h;
            Native.FPDF_GetPageSizeByIndex(doc, i, out w, out h);
            sizes[i] = new SizeF((float)w, (float)h);
        }
        ResetSearch();
        ClearCache();
        scrollX = scrollY = 0;
        Layout_();
        Changed();
    }

    public void Clear()
    {
        Generation++;
        ahead.Stop();
        CloseText();
        ClearSelection();
        ReleasePages();
        ClearCache();
        sizes = new SizeF[0];
        boxes = new Rectangle[0];
        content = Size.Empty;
        scrollX = scrollY = 0;
        ResetSearch();
        back.Clear();
        doc = IntPtr.Zero;
        Invalidate();
    }

    void Layout_()
    {
        float scale = zoom * dpi;
        int widest = 0;
        foreach (var s in sizes) widest = Math.Max(widest, (int)Math.Round(s.Width * scale));
        int full = Math.Max(ClientSize.Width, widest + 2 * Gap);
        boxes = new Rectangle[sizes.Length];
        int y = Gap;
        for (int i = 0; i < sizes.Length; i++)
        {
            int w = Math.Max(1, (int)Math.Round(sizes[i].Width * scale));
            int h = Math.Max(1, (int)Math.Round(sizes[i].Height * scale));
            boxes[i] = new Rectangle((full - w) / 2, y, w, h);
            y += h + Gap;
        }
        content = new Size(full, y + Theme.S(60)); // room for the floating bar
        Clamp();
    }

    void Clamp()
    {
        scrollX = Math.Max(0, Math.Min(scrollX, content.Width - ClientSize.Width));
        scrollY = Math.Max(0, Math.Min(scrollY, content.Height - ClientSize.Height));
    }

    void Changed()
    {
        Clamp();
        Invalidate();
        if (ViewChanged != null) ViewChanged(this, EventArgs.Empty);
    }

    public void ScrollBy(int dx, int dy)
    {
        scrollX += dx;
        scrollY += dy;
        Changed();
    }

    public void GoToPage(int index)
    {
        if (index < 0 || index >= boxes.Length) return;
        scrollY = boxes[index].Y - Gap;
        Changed();
    }

    bool fitted;       // keeps fitting the width while the window changes size
    float fitMost = 4f;

    public void SetZoom(float value)
    {
        fitted = false;
        value = Math.Max(0.25f, Math.Min(4f, value));
        if (value == zoom) return;
        // keep the same spot of the same page at the top of the window
        int page = CurrentPage;
        float inside = boxes.Length > 0 ? (scrollY - boxes[page].Y) / (float)boxes[page].Height : 0;
        float across = content.Width > 0 ? (scrollX + ClientSize.Width / 2f) / content.Width : 0.5f;
        zoom = value;
        ClearCache();
        Layout_();
        if (boxes.Length > 0)
        {
            scrollY = boxes[page].Y + (int)(inside * boxes[page].Height);
            scrollX = (int)(across * content.Width - ClientSize.Width / 2f);
        }
        Changed();
    }

    public void FitWidth(float most = 4f)
    {
        if (sizes.Length == 0 || ClientSize.Width < Theme.S(100)) return;
        SetZoom(Math.Min(most, (ClientSize.Width - 2 * Gap - Theme.S(12)) / (sizes[CurrentPage].Width * dpi)));
        fitted = true;
        fitMost = most;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (sizes.Length == 0) return;
        Layout_();
        if (fitted) FitWidth(fitMost);
        Changed();
    }

    // ---- painting ----

    void ClearCache()
    {
        foreach (var bitmap in cache.Values) bitmap.Dispose();
        cache.Clear();
        order.Clear();
        cacheBytes = 0;
    }

    Bitmap Render(IntPtr page, Rectangle box, int column, int row)
    {
        int w = Math.Min(Tile, box.Width - column * Tile);
        int h = Math.Min(Tile, box.Height - row * Tile);
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        IntPtr target = Native.FPDFBitmap_CreateEx(w, h, 4, data.Scan0, data.Stride);
        Native.FPDFBitmap_FillRect(target, 0, 0, w, h, 0xFFFFFFFF);
        // the page is offset so this tile's corner lands on the bitmap's corner; 1 = draw annotations
        Native.FPDF_RenderPageBitmap(target, page, -column * Tile, -row * Tile, box.Width, box.Height, 0, 1);
        Native.FPDFBitmap_Destroy(target);
        bitmap.UnlockBits(data);
        return bitmap;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Canvas);
        if (sizes.Length == 0) { PaintWelcome(g); PaintToast(g); return; }

        var view = new Rectangle(scrollX, scrollY, ClientSize.Width, ClientSize.Height);
        var used = new HashSet<long>();
        for (int i = 0; i < boxes.Length; i++)
        {
            Rectangle box = boxes[i];
            if (box.Bottom < view.Top) continue;
            if (box.Top > view.Bottom) break;
            var screen = new Rectangle(box.X - scrollX, box.Y - scrollY, box.Width, box.Height);
            using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                g.FillRectangle(shadow, screen.X + Theme.S(2), screen.Y + Theme.S(3), screen.Width, screen.Height);

            var visible = Rectangle.Intersect(box, view);
            if (visible.Width <= 0 || visible.Height <= 0) continue;
            for (int row = (visible.Top - box.Y) / Tile; row <= (visible.Bottom - 1 - box.Y) / Tile; row++)
                for (int column = (visible.Left - box.X) / Tile; column <= (visible.Right - 1 - box.X) / Tile; column++)
                {
                    long key = ((long)i << 32) | ((long)row << 16) | (uint)column;
                    Bitmap tile;
                    if (cache.TryGetValue(key, out tile)) order.Remove(key);
                    else
                    {
                        tile = Render(Page(i), box, column, row);
                        cache[key] = tile;
                        cacheBytes += tile.Width * tile.Height * 4L;
                    }
                    order.AddLast(key);
                    used.Add(key);
                    g.CompositingMode = CompositingMode.SourceCopy;
                    if (night) g.DrawImage(tile, new Rectangle(screen.X + column * Tile, screen.Y + row * Tile, tile.Width, tile.Height), 0, 0, tile.Width, tile.Height, GraphicsUnit.Pixel, Dim);
                    else g.DrawImageUnscaled(tile, screen.X + column * Tile, screen.Y + row * Tile);
                    g.CompositingMode = CompositingMode.SourceOver;
                }
            PaintHits(g, i, screen);
            PaintSelection(g, i, screen);
        }
        while (cacheBytes > CacheLimit && order.First != null && !used.Contains(order.First.Value))
        {
            long old = order.First.Value;
            order.RemoveFirst();
            cacheBytes -= cache[old].Width * cache[old].Height * 4L;
            cache[old].Dispose();
            cache.Remove(old);
        }
        PaintScrollbars(g);
        PaintToast(g);
        ahead.Start();
    }

    // Renders one missing tile within a screen above or below, then waits for the next tick.
    void RenderAhead()
    {
        var near = new Rectangle(scrollX, scrollY - ClientSize.Height, ClientSize.Width, ClientSize.Height * 3);
        for (int i = 0; i < boxes.Length; i++)
        {
            var area = Rectangle.Intersect(boxes[i], near);
            if (area.Width <= 0 || area.Height <= 0) continue;
            Rectangle box = boxes[i];
            for (int row = (area.Top - box.Y) / Tile; row <= (area.Bottom - 1 - box.Y) / Tile; row++)
                for (int column = (area.Left - box.X) / Tile; column <= (area.Right - 1 - box.X) / Tile; column++)
                {
                    long key = ((long)i << 32) | ((long)row << 16) | (uint)column;
                    if (cache.ContainsKey(key)) continue;
                    if (!MakeRoom(Tile * Tile * 4L, near)) { ahead.Stop(); return; }
                    Bitmap tile = Render(Page(i), box, column, row);
                    cache[key] = tile;
                    order.AddFirst(key); // first to be dropped if never shown
                    cacheBytes += tile.Width * tile.Height * 4L;
                    return;
                }
        }
        ahead.Stop();
    }

    // Drops the oldest tiles lying outside 'keep' until 'bytes' more will fit.
    bool MakeRoom(long bytes, Rectangle keep)
    {
        for (var node = order.First; node != null && cacheBytes + bytes > CacheLimit; )
        {
            var next = node.Next;
            long key = node.Value;
            int page = (int)(key >> 32), row = (int)((key >> 16) & 0xFFFF), column = (int)(key & 0xFFFF);
            if (!keep.IntersectsWith(new Rectangle(boxes[page].X + column * Tile, boxes[page].Y + row * Tile, Tile, Tile)))
            {
                order.Remove(node);
                cacheBytes -= cache[key].Width * cache[key].Height * 4L;
                cache[key].Dispose();
                cache.Remove(key);
            }
            node = next;
        }
        return cacheBytes + bytes <= CacheLimit;
    }

    void PaintWelcome(Graphics g) { }

    // ---- short messages ----

    string toast;
    readonly Timer toastTimer = new Timer { Interval = 3000 };

    public void ShowToast(string message)
    {
        toast = message;
        toastTimer.Stop();
        toastTimer.Start();
        Invalidate();
    }

    void PaintToast(Graphics g)
    {
        if (toast == null) return;
        var size = TextRenderer.MeasureText(toast, Theme.Ui);
        int w = Math.Min(size.Width + Theme.S(32), ClientSize.Width - Theme.S(24)), h = Theme.S(36);
        var box = new Rectangle((ClientSize.Width - w) / 2, Theme.S(14), w, h);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.Round(box, Theme.S(10)))
        using (var brush = new SolidBrush(Theme.Field))
            g.FillPath(brush, path);
        TextRenderer.DrawText(g, toast, Theme.Ui, box, Theme.Text, Theme.Field, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    // ---- scrollbars ----

    Rectangle Thumb(bool vertical)
    {
        int view = vertical ? ClientSize.Height : ClientSize.Width;
        int total = vertical ? content.Height : content.Width;
        if (total <= view || view <= 0) return Rectangle.Empty;
        int length = Math.Max(Theme.S(36), (int)((long)view * view / total));
        int at = (int)((long)(vertical ? scrollY : scrollX) * (view - length) / (total - view));
        int thick = Theme.S(8), inset = Theme.S(3);
        return vertical
            ? new Rectangle(ClientSize.Width - thick - inset, at, thick, length)
            : new Rectangle(at, ClientSize.Height - thick - inset, length, thick);
    }

    void PaintScrollbars(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int axis = 1; axis <= 2; axis++)
        {
            var thumb = Thumb(axis == 1);
            if (thumb.IsEmpty) continue;
            using (var path = Theme.Round(thumb, Theme.S(4)))
            using (var brush = new SolidBrush(dragAxis == axis ? Theme.Accent : Color.FromArgb(170, 140, 140, 140)))
                g.FillPath(brush, path);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if (e.Button == MouseButtons.XButton1) GoBack();
        if (e.Button != MouseButtons.Left || sizes.Length == 0) return;
        pressed = e.Location;
        bool vertical = e.X >= ClientSize.Width - Theme.S(16);
        bool horizontal = !vertical && e.Y >= ClientSize.Height - Theme.S(16);
        var thumb = Thumb(vertical);
        if (!vertical && !horizontal || thumb.IsEmpty) { SelectDown(e); return; }
        dragAxis = vertical ? 1 : 2;
        int position = vertical ? e.Y : e.X;
        int start = vertical ? thumb.Y : thumb.X;
        int length = vertical ? thumb.Height : thumb.Width;
        dragOffset = position >= start && position < start + length ? position - start : length / 2;
        Drag(position);
    }

    void Drag(int position)
    {
        bool vertical = dragAxis == 1;
        var thumb = Thumb(vertical);
        int view = vertical ? ClientSize.Height : ClientSize.Width;
        int total = vertical ? content.Height : content.Width;
        int room = view - (vertical ? thumb.Height : thumb.Width);
        if (room <= 0) return;
        int value = (int)((long)(position - dragOffset) * (total - view) / room);
        if (vertical) scrollY = value; else scrollX = value;
        Changed();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragAxis != 0) Drag(dragAxis == 1 ? e.Y : e.X);
        else SelectMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        dragAxis = 0;
        SelectUp(e);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if ((ModifierKeys & Keys.Control) != 0) SetZoom(zoom * (float)Math.Pow(1.1, e.Delta / 120.0));
        else if ((ModifierKeys & Keys.Shift) != 0) ScrollBy(-e.Delta * Theme.S(90) / 120, 0);
        else ScrollBy(0, -e.Delta * Theme.S(90) / 120);
    }

    RectangleF PageRect(IntPtr page, IntPtr text, int index, int rect)
    {
        double left, top, right, bottom;
        Native.FPDFText_GetRect(text, rect, out left, out top, out right, out bottom);
        const int k = 100; // keeps two decimals through PDFium's integer device coordinates
        int w = (int)(sizes[index].Width * k), h = (int)(sizes[index].Height * k), ax, ay, bx, by;
        Native.FPDF_PageToDevice(page, 0, 0, w, h, 0, left, top, out ax, out ay);
        Native.FPDF_PageToDevice(page, 0, 0, w, h, 0, right, bottom, out bx, out by);
        return RectangleF.FromLTRB(Math.Min(ax, bx) / (float)k, Math.Min(ay, by) / (float)k, Math.Max(ax, bx) / (float)k, Math.Max(ay, by) / (float)k);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { ahead.Dispose(); ClearCache(); toastTimer.Dispose(); }
        base.Dispose(disposing);
    }
}
