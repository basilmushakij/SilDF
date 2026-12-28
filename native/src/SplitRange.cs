using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// "1-3,5": those pages into one file, and optionally everything else into a second one.
public static class RangeSplit
{
    // Page numbers not named in 'range', as a range string; empty when nothing is left.
    public static string Rest(string range, int pageCount)
    {
        var picked = new HashSet<int>(Pdf.ParseRange(range, pageCount));
        return string.Join(",", Enumerable.Range(0, pageCount).Where(p => !picked.Contains(p)).Select(p => (p + 1).ToString()).ToArray());
    }

    // Writes 'output', and the remaining pages beside it when asked. Returns the second file or null.
    public static string Save(string source, string range, string output, bool alsoRest, string password)
    {
        string rest = "";
        int count;
        IntPtr doc = Pdf.Open(source, password);
        try { count = Pdf.Count(doc); }
        finally { Pdf.Close(doc); }
        if (alsoRest)
        {
            rest = Rest(range, count);
            if (rest.Length == 0) throw new ArgumentException(L.T("เลือกครบทุกหน้าแล้ว ไม่มีหน้าที่เหลือให้ทำไฟล์ที่สอง", "Every page is chosen, so there is nothing left for a second file"));
        }
        Pdf.Extract(source, range, output, password);
        if (rest.Length == 0) return null;
        string other = Pdf.FreeName(Path.GetDirectoryName(output), Path.GetFileNameWithoutExtension(output) + L.T(" ที่เหลือ.pdf", " rest.pdf"));
        Pdf.Extract(source, rest, other, password);
        return other;
    }
}

public class SplitRangeForm : DarkForm
{
    readonly Field range;
    readonly CheckBox rest = new CheckBox { Text = L.T("ทำไฟล์ที่สองจากหน้าที่เหลือด้วย", "Also make a second file from the other pages"), Checked = true, AutoSize = true };
    readonly Label info = new Label { AutoSize = true };
    public string Range { get { return range.Box.Text.Trim(); } }
    public bool AlsoRest { get { return rest.Checked; } }

    public SplitRangeForm(int pageCount) : base(L.T("แยกตามช่วงหน้า", "Split by page range"), 420, 210)
    {
        Controls.Add(new Label { Text = L.T("หน้าที่ต้องการ (มีทั้งหมด ", "Pages you want (the file has ") + pageCount + L.T(" หน้า)", " pages)"), AutoSize = true, Location = new Point(Theme.S(16), Theme.S(16)) });
        range = new Field(Theme.S(388), L.T("เช่น 1-3,5", "e.g. 1-3,5")) { Location = new Point(Theme.S(16), Theme.S(42)) };
        info.Location = new Point(Theme.S(16), Theme.S(84));
        info.ForeColor = Theme.Muted;
        rest.Location = new Point(Theme.S(16), Theme.S(116));
        var ok = new FlatButton("", L.T("ต่อไป", "Next"), true) { Width = Theme.S(90), Enabled = false };
        ok.Location = new Point(Theme.S(314), Theme.S(160));
        var cancel = new FlatButton("", L.T("ยกเลิก", "Cancel")) { Outline = true, Width = Theme.S(90) };
        cancel.Location = new Point(Theme.S(218), Theme.S(160));
        cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
        ok.Click += (s, e) => DialogResult = DialogResult.OK;
        Action check = () =>
        {
            bool good = false;
            try
            {
                int picked = Pdf.ParseRange(Range, pageCount).Count;
                good = picked > 0 && (!AlsoRest || RangeSplit.Rest(Range, pageCount).Length > 0);
                info.Text = picked == 0 ? "" : L.T("ไฟล์ที่ 1: ", "File 1: ") + picked + L.T(" หน้า", " pages") + (AlsoRest ? L.T("  ไฟล์ที่ 2: ", "  File 2: ") + (pageCount - new HashSet<int>(Pdf.ParseRange(Range, pageCount)).Count) + L.T(" หน้า", " pages") : "");
            }
            catch (ArgumentException) { info.Text = Range.Length == 0 ? "" : L.T("พิมพ์เลขหน้าแบบ 1-3,5", "Type page numbers like 1-3,5"); }
            ok.Enabled = good;
            ok.Invalidate();
        };
        range.Box.TextChanged += (s, e) => check();
        rest.CheckedChanged += (s, e) => check();
        range.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && ok.Enabled) { e.SuppressKeyPress = true; DialogResult = DialogResult.OK; } };
        Controls.AddRange(new Control[] { range, info, rest, ok, cancel });
        ActiveControl = range;
    }
}
