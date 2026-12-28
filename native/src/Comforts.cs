using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Small things that make reading easier: resume where you left off, reopen a closed tab,
// full screen and a darker page.
public partial class MainForm
{
    static string PlacesFile { get { return Path.Combine(Pdf.DataDir, "pages.txt"); } }
    readonly Stack<string> closed = new Stack<string>();

    static List<string> Places()
    {
        try { return File.Exists(PlacesFile) ? File.ReadAllLines(PlacesFile).ToList() : new List<string>(); }
        catch (IOException) { return new List<string>(); }
        catch (UnauthorizedAccessException) { return new List<string>(); }
    }

    // The page last read in a file, or 0.
    public static int PlaceOf(string file)
    {
        string key = Pdf.Key(file) + "\t";
        int page;
        foreach (string line in Places())
            if (line.StartsWith(key) && int.TryParse(line.Substring(key.Length), out page)) return page;
        return 0;
    }

    void SavePlace()
    {
        if (active < 0 || doc == IntPtr.Zero) return;
        string key = Pdf.Key(tabs[active].Path);
        var lines = Places();
        lines.RemoveAll(l => l.StartsWith(key + "\t"));
        lines.Insert(0, key + "\t" + View.CurrentPage);
        try { File.WriteAllLines(PlacesFile, lines.Take(200).ToArray()); }
        catch (IOException) { } // only a convenience
        catch (UnauthorizedAccessException) { }
    }

    public void ReopenClosed()
    {
        while (closed.Count > 0)
        {
            string file = closed.Pop();
            if (!File.Exists(file)) continue;
            OpenFile(file);
            return;
        }
    }

    bool full;
    FormWindowState before;

    public void ToggleFullScreen()
    {
        if (!full && doc == IntPtr.Zero) return;
        full = !full;
        SuspendLayout();
        if (full)
        {
            before = WindowState;
            top.Visible = Pages.Visible = false;
            ShowFrame(false);
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = before;
            ShowFrame(true);
            top.Visible = doc != IntPtr.Zero;
            Pages.Visible = wantSidebar && doc != IntPtr.Zero;
        }
        ResumeLayout();
        if (full) View.ShowToast(L.T("เต็มจอ · กด Esc เพื่อออก", "Full screen · press Esc to leave"));
        View.Focus();
    }

    static string NightFile { get { return Path.Combine(Pdf.DataDir, "night.txt"); } }

    public void ToggleNight()
    {
        View.Night = !View.Night;
        try { File.WriteAllText(NightFile, View.Night ? "on" : "off"); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
