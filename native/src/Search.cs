using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

// Search: every match on screen is tinted, the current one outlined, and the total counted
// a few pages at a time so typing never stalls.
public partial class PageView
{
    struct Match { public int Char, Length; }

    string needle;
    readonly Dictionary<int, List<Match>> found = new Dictionary<int, List<Match>>();
    readonly Dictionary<int, List<RectangleF[]>> boxesOf = new Dictionary<int, List<RectangleF[]>>();
    int hitPage = -1, hitIndex;
    int counted; // pages scanned by the counter, from the first
    readonly Timer counter = new Timer { Interval = 15 };
    public event Action SearchChanged;

    public int HitPage { get { return hitPage; } }
    public bool CountComplete { get { return needle != null && counted >= sizes.Length; } }

    public int MatchCount
    {
        get
        {
            int n = 0;
            foreach (var list in found.Values) n += list.Count;
            return n;
        }
    }

    // Which match is current, counting from 1 over the whole document.
    public int MatchNumber
    {
        get
        {
            if (hitPage < 0) return 0;
            int n = hitIndex + 1;
            foreach (var pair in found)
                if (pair.Key < hitPage) n += pair.Value.Count;
            return n;
        }
    }

    public void ResetSearch()
    {
        counter.Stop();
        needle = null;
        hitPage = -1;
        hitIndex = counted = 0;
        found.Clear();
        boxesOf.Clear();
        Invalidate();
        if (SearchChanged != null) SearchChanged();
    }

    List<Match> Scan(int index)
    {
        List<Match> list;
        if (found.TryGetValue(index, out list)) return list;
        list = new List<Match>();
        IntPtr page = Pdf.Shown(doc, index);
        IntPtr text = Native.FPDFText_LoadPage(page);
        IntPtr find = Native.FPDFText_FindStart(text, Encoding.Unicode.GetBytes(needle + "\0"), 0, 0);
        while (find != IntPtr.Zero && Native.FPDFText_FindNext(find) != 0)
            list.Add(new Match { Char = Native.FPDFText_GetSchResultIndex(find), Length = Native.FPDFText_GetSchCount(find) });
        if (find != IntPtr.Zero) Native.FPDFText_FindClose(find);
        Native.FPDFText_ClosePage(text);
        Native.FPDF_ClosePage(page);
        found[index] = list;
        return list;
    }

    void CountMore()
    {
        if (needle == null || doc == IntPtr.Zero) { counter.Stop(); return; }
        var time = System.Diagnostics.Stopwatch.StartNew();
        while (counted < sizes.Length && time.ElapsedMilliseconds < 12) Scan(counted++);
        if (counted >= sizes.Length) counter.Stop();
        Invalidate();
        if (SearchChanged != null) SearchChanged();
    }

    public bool FindNext(string wanted) { return Find(wanted, 1); }
    public bool FindPrevious(string wanted) { return Find(wanted, -1); }

    bool Find(string wanted, int step)
    {
        if (sizes.Length == 0 || string.IsNullOrEmpty(wanted)) return false;
        bool fresh = wanted != needle;
        if (fresh)
        {
            ResetSearch();
            needle = wanted;
            counter.Start();
        }
        int page = fresh || hitPage < 0 ? CurrentPage : hitPage;
        int index = fresh || hitPage < 0 ? (step > 0 ? 0 : int.MaxValue) : hitIndex + step;
        // one extra round so the page we started on is also looked at from its other end
        for (int tried = 0; tried <= sizes.Length; tried++)
        {
            var list = Scan(page);
            if (index == int.MaxValue) index = list.Count - 1;
            if (index >= 0 && index < list.Count)
            {
                Go(page, index);
                return true;
            }
            page = (page + step + sizes.Length) % sizes.Length;
            index = step > 0 ? 0 : int.MaxValue;
        }
        return false;
    }

    void Go(int page, int index)
    {
        hitPage = page;
        hitIndex = index;
        var rects = Rects(page)[index];
        float top = rects.Length > 0 ? rects[0].Y * zoom * dpi : 0;
        scrollY = boxes[page].Y + (int)top - ClientSize.Height / 3;
        Changed();
        if (SearchChanged != null) SearchChanged();
    }

    List<RectangleF[]> Rects(int index)
    {
        List<RectangleF[]> all;
        if (boxesOf.TryGetValue(index, out all)) return all;
        all = new List<RectangleF[]>();
        IntPtr text = Text_(index);
        foreach (var match in Scan(index))
        {
            var rects = new RectangleF[Math.Max(0, Native.FPDFText_CountRects(text, match.Char, match.Length))];
            for (int r = 0; r < rects.Length; r++) rects[r] = PageRect(openPage, text, index, r);
            all.Add(rects);
        }
        boxesOf[index] = all;
        return all;
    }

    void PaintHits(Graphics g, int index, Rectangle screen)
    {
        if (needle == null || !found.ContainsKey(index) || found[index].Count == 0) return;
        float scale = zoom * dpi;
        var all = Rects(index);
        using (var faint = new SolidBrush(Color.FromArgb(70, 255, 214, 0)))
        using (var strong = new SolidBrush(Color.FromArgb(110, 255, 140, 0)))
        using (var pen = new Pen(Color.FromArgb(255, 120, 0), Theme.S(2)))
            for (int m = 0; m < all.Count; m++)
            {
                bool current = index == hitPage && m == hitIndex;
                foreach (var r in all[m])
                {
                    var box = new RectangleF(screen.X + r.X * scale - 1, screen.Y + r.Y * scale - 1, r.Width * scale + 2, r.Height * scale + 2);
                    g.FillRectangle(current ? strong : faint, box);
                    if (current) g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
                }
            }
    }
}
