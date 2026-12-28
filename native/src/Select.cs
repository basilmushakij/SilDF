using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

// Dragging over the page selects text; Ctrl+C or the right-click menu copies it.
public partial class PageView
{
    int anchorPage = -1, anchorChar, endPage = -1, endChar;
    bool selecting;
    int openIndex = -1;
    IntPtr openPage, openText;
    readonly Dictionary<int, List<RectangleF>> marks = new Dictionary<int, List<RectangleF>>();

    public bool HasSelection { get { return anchorPage >= 0 && endPage >= 0; } }

    IntPtr Text_(int index)
    {
        if (index == openIndex) return openText;
        CloseText();
        openPage = Pdf.Shown(doc, index);
        openText = Native.FPDFText_LoadPage(openPage);
        openIndex = index;
        return openText;
    }

    // Must run while the document is still open.
    void CloseText()
    {
        if (openIndex < 0) return;
        Native.FPDFText_ClosePage(openText);
        Native.FPDF_ClosePage(openPage);
        openIndex = -1;
    }

    public void ClearSelection()
    {
        anchorPage = endPage = -1;
        selecting = false;
        marks.Clear();
        Invalidate();
    }

    public void SelectRange(int page, int from, int to)
    {
        anchorPage = endPage = page;
        anchorChar = from;
        endChar = to;
        marks.Clear();
        Invalidate();
    }

    public void SelectPage(int page)
    {
        if (page < 0 || page >= sizes.Length) return;
        int count = Native.FPDFText_CountChars(Text_(page));
        if (count > 0) SelectRange(page, 0, count - 1);
    }

    int PageUnder(Point p)
    {
        int y = p.Y + scrollY, best = -1, distance = int.MaxValue;
        for (int i = 0; i < boxes.Length; i++)
        {
            int d = y < boxes[i].Top ? boxes[i].Top - y : y > boxes[i].Bottom ? y - boxes[i].Bottom : 0;
            if (d < distance) { distance = d; best = i; }
            if (boxes[i].Top > y) break;
        }
        return best;
    }

    // Character at a screen point, or -1. 'reach' widens the catch sideways while dragging.
    int CharAt(int index, Point p, double reach)
    {
        IntPtr text = Text_(index);
        var box = boxes[index];
        double x, y;
        Native.FPDF_DeviceToPage(openPage, box.X - scrollX, box.Y - scrollY, box.Width, box.Height, 0, p.X, p.Y, out x, out y);
        int found = Native.FPDFText_GetCharIndexAtPos(text, x, y, 6, 6);
        if (found < 0 && reach > 6) found = Native.FPDFText_GetCharIndexAtPos(text, x, y, reach, 6);
        return found;
    }

    void SelectDown(MouseEventArgs e)
    {
        ClearSelection();
        int page = PageUnder(e.Location);
        if (page < 0) return;
        int at = CharAt(page, e.Location, 6);
        if (at < 0) return;
        anchorPage = page;
        anchorChar = at;
        selecting = true;
    }

    void SelectMove(MouseEventArgs e)
    {
        if (!selecting)
        {
            int under = sizes.Length == 0 ? -1 : PageUnder(e.Location);
            int target;
            string address;
            Cursor = under >= 0 && LinkAt(e.Location, out target, out address) ? Cursors.Hand : under >= 0 && CharAt(under, e.Location, 6) >= 0 ? Cursors.IBeam : Cursors.Default;
            return;
        }
        if (e.Y < 0) ScrollBy(0, -Theme.S(40));
        else if (e.Y > ClientSize.Height) ScrollBy(0, Theme.S(40));
        int page = PageUnder(e.Location);
        int at = page < 0 ? -1 : CharAt(page, e.Location, 600);
        if (at < 0 || page == endPage && at == endChar) return;
        endPage = page;
        endChar = at;
        marks.Clear();
        Invalidate();
    }

    void SelectUp(MouseEventArgs e)
    {
        selecting = false;
        if (e.Button == MouseButtons.Left && sizes.Length > 0 && !HasSelection && Math.Abs(e.X - pressed.X) + Math.Abs(e.Y - pressed.Y) < 5) FollowLink(e.Location);
        if (e.Button != MouseButtons.Right || sizes.Length == 0) return;
        var menu = Theme.Menu();
        menu.Items.Add(new ToolStripMenuItem(L.T("คัดลอก", "Copy"), null, (s, a) => CopySelection()) { ShortcutKeyDisplayString = "Ctrl+C", Enabled = HasSelection });
        menu.Items.Add(new ToolStripMenuItem(L.T("เลือกทั้งหน้า", "Select page"), null, (s, a) => SelectPage(PageUnder(e.Location))) { ShortcutKeyDisplayString = "Ctrl+A" });
        if (back.Count > 0) menu.Items.Add(new ToolStripMenuItem(L.T("กลับไปที่เดิม", "Go back"), null, (s, a) => GoBack()) { ShortcutKeyDisplayString = "Alt+←" });
        menu.Show(this, e.Location);
    }

    // The part of page 'index' that is selected, as first character and length.
    bool Range(int index, out int from, out int count)
    {
        from = count = 0;
        if (!HasSelection) return false;
        int firstPage = anchorPage, firstChar = anchorChar, lastPage = endPage, lastChar = endChar;
        if (lastPage < firstPage || lastPage == firstPage && lastChar < firstChar)
        {
            firstPage = endPage; firstChar = endChar; lastPage = anchorPage; lastChar = anchorChar;
        }
        if (index < firstPage || index > lastPage) return false;
        int total = Native.FPDFText_CountChars(Text_(index));
        from = index == firstPage ? firstChar : 0;
        int last = index == lastPage ? lastChar : total - 1;
        count = last - from + 1;
        return count > 0;
    }

    public bool HasText(int page)
    {
        return page >= 0 && page < sizes.Length && Native.FPDFText_CountChars(Text_(page)) > 0;
    }

    public string SelectedText()
    {
        var all = new StringBuilder();
        for (int i = Math.Min(anchorPage, endPage); HasSelection && i <= Math.Max(anchorPage, endPage); i++)
        {
            int from, count;
            if (!Range(i, out from, out count)) continue;
            var wide = new byte[(count + 1) * 2];
            int got = Native.FPDFText_GetText(Text_(i), from, count, wide);
            if (all.Length > 0) all.Append("\r\n");
            all.Append(Encoding.Unicode.GetString(wide, 0, Math.Max(0, got - 1) * 2));
        }
        return ThaiText.Fix(all.ToString());
    }

    public void CopySelection()
    {
        string text = SelectedText();
        if (text.Length == 0)
        {
            if (sizes.Length > 0 && !HasText(CurrentPage)) ShowToast(L.T("หน้านี้เป็นภาพ คัดลอกข้อความไม่ได้ ใช้ปุ่ม AI > OCR", "This page is a picture and has no text to copy. Use AI > OCR"));
            return;
        }
        try
        {
            Clipboard.SetText(text);
            ShowToast(L.T("คัดลอกแล้ว", "Copied"));
        }
        catch (System.Runtime.InteropServices.ExternalException) { ShowToast(L.T("คลิปบอร์ดไม่ว่าง ลองอีกครั้ง", "The clipboard is busy, try again")); }
    }

    void PaintSelection(Graphics g, int index, Rectangle screen)
    {
        if (!HasSelection) return;
        List<RectangleF> rects;
        if (!marks.TryGetValue(index, out rects))
        {
            rects = new List<RectangleF>();
            int from, count;
            if (Range(index, out from, out count))
            {
                IntPtr text = Text_(index);
                for (int r = 0, n = Native.FPDFText_CountRects(text, from, count); r < n; r++)
                    rects.Add(PageRect(openPage, text, index, r));
            }
            marks[index] = rects;
        }
        float scale = zoom * dpi;
        using (var fill = new SolidBrush(Color.FromArgb(80, Theme.Accent)))
            foreach (var r in rects)
                g.FillRectangle(fill, screen.X + r.X * scale, screen.Y + r.Y * scale, r.Width * scale, r.Height * scale);
    }
}
