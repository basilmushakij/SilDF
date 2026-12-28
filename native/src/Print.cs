using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

public static class Printing
{
    public static void Ask(IWin32Window owner, IntPtr doc, string name, int currentPage)
    {
        using (var job = new PrintDocument())
        using (var dialog = new PrintDialog { Document = job, UseEXDialog = true, AllowSomePages = true, AllowCurrentPage = true })
        {
            int count = Native.FPDF_GetPageCount(doc);
            job.DocumentName = name;
            job.PrinterSettings.MinimumPage = 1;
            job.PrinterSettings.MaximumPage = count;
            job.PrinterSettings.FromPage = 1;
            job.PrinterSettings.ToPage = count;
            if (dialog.ShowDialog(owner) != DialogResult.OK) return;
            var range = job.PrinterSettings.PrintRange;
            int first = range == PrintRange.SomePages ? job.PrinterSettings.FromPage - 1 : range == PrintRange.CurrentPage ? currentPage : 0;
            int last = range == PrintRange.SomePages ? job.PrinterSettings.ToPage - 1 : range == PrintRange.CurrentPage ? currentPage : count - 1;
            Run(job, doc, first, last);
        }
    }

    // Sends pages first..last (from zero), each fitted to the paper and turned to match it.
    public static void Run(PrintDocument job, IntPtr doc, int first, int last)
    {
        int index = Math.Max(0, first);
        last = Math.Min(last, Native.FPDF_GetPageCount(doc) - 1);
        job.QueryPageSettings += (s, e) =>
        {
            double w, h;
            Native.FPDF_GetPageSizeByIndex(doc, index, out w, out h);
            e.PageSettings.Landscape = w > h;
        };
        job.PrintPage += (s, e) =>
        {
            float dpiX = e.Graphics.DpiX, dpiY = e.Graphics.DpiY;
            var area = e.PageSettings.PrintableArea; // hundredths of an inch, as the paper stands upright
            float wide = e.PageSettings.Landscape ? area.Height : area.Width;
            float tall = e.PageSettings.Landscape ? area.Width : area.Height;
            double w, h;
            Native.FPDF_GetPageSizeByIndex(doc, index, out w, out h);
            double paperW = wide / 100.0 * dpiX, paperH = tall / 100.0 * dpiY;
            double scale = Math.Min(paperW / (w / 72 * dpiX), paperH / (h / 72 * dpiY));
            int pw = (int)(w / 72 * dpiX * scale), ph = (int)(h / 72 * dpiY * scale);
            IntPtr page = Pdf.Shown(doc, index);
            IntPtr dc = e.Graphics.GetHdc();
            try { Native.FPDF_RenderPage(dc, page, (int)(paperW - pw) / 2, (int)(paperH - ph) / 2, pw, ph, 0, 0x800 | 1); }
            finally
            {
                e.Graphics.ReleaseHdc(dc);
                Native.FPDF_ClosePage(page);
            }
            e.HasMorePages = ++index <= last;
        };
        job.Print();
    }
}
