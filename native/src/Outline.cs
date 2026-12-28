using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

// The document's own table of contents.
public class OutlineItem
{
    public string Title;
    public int Page, Level;

    public static List<OutlineItem> Read(IntPtr doc)
    {
        var list = new List<OutlineItem>();
        Walk(doc, IntPtr.Zero, 0, list, new HashSet<IntPtr>());
        return list;
    }

    static void Walk(IntPtr doc, IntPtr parent, int level, List<OutlineItem> list, HashSet<IntPtr> seen)
    {
        // 'seen' and the limits stop a damaged file that points back at itself
        for (IntPtr mark = Native.FPDFBookmark_GetFirstChild(doc, parent); mark != IntPtr.Zero && list.Count < 2000 && seen.Add(mark); mark = Native.FPDFBookmark_GetNextSibling(doc, mark))
        {
            var buffer = new byte[1024];
            uint length = Native.FPDFBookmark_GetTitle(mark, buffer, (uint)buffer.Length);
            string title = length > 2 && length <= buffer.Length ? Encoding.Unicode.GetString(buffer, 0, (int)length - 2) : "…";
            IntPtr dest = Native.FPDFBookmark_GetDest(doc, mark);
            if (dest == IntPtr.Zero)
            {
                IntPtr action = Native.FPDFBookmark_GetAction(mark);
                if (action != IntPtr.Zero && Native.FPDFAction_GetType(action) == 1) dest = Native.FPDFAction_GetDest(doc, action);
            }
            int page = dest == IntPtr.Zero ? -1 : Native.FPDFDest_GetDestPageIndex(doc, dest);
            list.Add(new OutlineItem { Title = title, Page = page, Level = level });
            if (level < 8) Walk(doc, mark, level + 1, list, seen);
        }
    }
}

// Links on the page: inside the document they jump (Alt+Left comes back); web addresses ask first.
public partial class PageView
{
    readonly Stack<int> back = new Stack<int>();
    Point pressed;

    // What is under the pointer: a page to go to (>= 0), a web address, or nothing.
    bool LinkAt(Point p, out int target, out string address)
    {
        target = -1;
        address = null;
        int index = PageUnder(p);
        if (index < 0 || !boxes[index].Contains(p.X + scrollX, p.Y + scrollY)) return false;
        Text_(index);
        var box = boxes[index];
        double x, y;
        Native.FPDF_DeviceToPage(openPage, box.X - scrollX, box.Y - scrollY, box.Width, box.Height, 0, p.X, p.Y, out x, out y);
        IntPtr link = Native.FPDFLink_GetLinkAtPoint(openPage, x, y);
        if (link == IntPtr.Zero) return false;
        IntPtr dest = Native.FPDFLink_GetDest(doc, link);
        IntPtr action = Native.FPDFLink_GetAction(link);
        if (dest == IntPtr.Zero && action != IntPtr.Zero)
        {
            uint type = Native.FPDFAction_GetType(action);
            if (type == 1) dest = Native.FPDFAction_GetDest(doc, action);
            else if (type == 3)
            {
                var buffer = new byte[2048];
                uint length = Native.FPDFAction_GetURIPath(doc, action, buffer, (uint)buffer.Length);
                if (length > 1 && length <= buffer.Length) address = Encoding.UTF8.GetString(buffer, 0, (int)length - 1);
            }
        }
        if (dest != IntPtr.Zero) target = Native.FPDFDest_GetDestPageIndex(doc, dest);
        return target >= 0 || IsWeb(address);
    }

    public static bool IsWeb(string address)
    {
        Uri uri;
        return address != null && Uri.TryCreate(address, UriKind.Absolute, out uri) && (uri.Scheme == "http" || uri.Scheme == "https" || uri.Scheme == "mailto");
    }

    public void Jump(int page)
    {
        if (page < 0 || page >= sizes.Length) return;
        back.Push(scrollY);
        GoToPage(page);
    }

    public void GoBack()
    {
        if (back.Count == 0) return;
        scrollY = back.Pop();
        Changed();
    }

    void FollowLink(Point p)
    {
        int target;
        string address;
        if (!LinkAt(p, out target, out address)) return;
        if (target >= 0) Jump(target);
        else if (SafeView.Active) ShowToast(L.T("โหมดปลอดภัยไม่เปิดลิงก์", "Links are off in safe view"));
        else if (MessageBox.Show(this, L.T("เปิดลิงก์นี้ไหม\n\n", "Open this link?\n\n") + new Uri(address).AbsoluteUri, L.T("ลิงก์ในเอกสาร", "Link in document"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            try { System.Diagnostics.Process.Start(new Uri(address).AbsoluteUri); }
            catch (System.ComponentModel.Win32Exception) { ShowToast(L.T("ไม่มีโปรแกรมสำหรับเปิดลิงก์นี้", "No program can open this link")); }
    }
}
