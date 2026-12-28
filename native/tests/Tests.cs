// Run with test.bat. Checks the file operations, then drives the real window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Tests
{
    static int failed;

    static int Dark(Bitmap image)
    {
        int n = 0;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y).GetBrightness() < 0.5f) n++;
        return n;
    }

    // Three pages with "apple" 2, 0 and 2 times, and a two-line table of contents.
    static void WriteBook(string path)
    {
        var texts = new[] { "apple and apple", "banana only", "apple pie apple" };
        var objects = new List<string> {
            "<< /Type /Catalog /Pages 2 0 R /Outlines 10 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 4 0 R 5 0 R] /Count 3 >>" };
        for (int i = 0; i < 3; i++) objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 400 600] /Contents " + (6 + i) + " 0 R /Resources << /Font << /F 9 0 R >> >> >>");
        foreach (string text in texts)
        {
            string body = "BT /F 18 Tf 40 500 Td (" + text + ") Tj ET";
            objects.Add("<< /Length " + body.Length + " >>\nstream\n" + body + "\nendstream");
        }
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
        objects.Add("<< /Type /Outlines /First 11 0 R /Last 12 0 R /Count 2 >>");
        objects.Add("<< /Title (First) /Parent 10 0 R /Next 12 0 R /Dest [3 0 R /Fit] >>");
        objects.Add("<< /Title (Third) /Parent 10 0 R /Prev 11 0 R /Dest [5 0 R /Fit] >>");
        var pdf = new StringBuilder("%PDF-1.7\n");
        var at = new List<int>();
        for (int i = 0; i < objects.Count; i++)
        {
            at.Add(pdf.Length);
            pdf.Append((i + 1) + " 0 obj\n" + objects[i] + "\nendobj\n");
        }
        int table = pdf.Length;
        pdf.Append("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
        foreach (int o in at) pdf.Append(o.ToString("0000000000") + " 00000 n \n");
        pdf.Append("trailer\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + table + "\n%%EOF");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
    }

    // One page whose only mark is the value of a text field (here a solid block).
    static void WriteForm(string path)
    {
        string look = "0 0 0 rg 0 0 100 20 re f";
        var objects = new[] {
            "<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] >> >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Annots [4 0 R] >>",
            "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (x) /F 4 /Rect [50 90 150 110] /P 3 0 R /AP << /N 5 0 R >> >>",
            "<< /Type /XObject /Subtype /Form /BBox [0 0 100 20] /Length " + look.Length + " >>\nstream\n" + look + "\nendstream" };
        var pdf = new StringBuilder("%PDF-1.7\n");
        var at = new int[objects.Length];
        for (int i = 0; i < objects.Length; i++)
        {
            at[i] = pdf.Length;
            pdf.Append((i + 1) + " 0 obj\n" + objects[i] + "\nendobj\n");
        }
        int table = pdf.Length;
        pdf.Append("xref\n0 " + (objects.Length + 1) + "\n0000000000 65535 f \n");
        foreach (int o in at) pdf.Append(o.ToString("0000000000") + " 00000 n \n");
        pdf.Append("trailer\n<< /Size " + (objects.Length + 1) + " /Root 1 0 R >>\nstartxref\n" + table + "\n%%EOF");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
    }

    static void Check(bool ok, string name)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
        if (!ok) failed++;
    }

    static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (Exception) { return true; }
    }

    static void TextPdf(string path, int pages)
    {
        var objects = new List<string> { "<< /Type /Catalog /Pages 2 0 R >>", null, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>" };
        var kids = new StringBuilder();
        for (int n = 1; n <= pages; n++)
        {
            var lines = new StringBuilder();
            for (int i = 0; i < 28; i++) lines.Append("BT /F1 14 Tf 60 " + (780 - i * 24) + " Td (Page " + n + " line " + i + " the quick brown fox) Tj ET\n");
            if (n == 3) lines.Append("BT /F1 20 Tf 60 60 Td (needle here) Tj ET\n");
            kids.Append(objects.Count + 1).Append(" 0 R ");
            objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents " + (objects.Count + 2) + " 0 R >>");
            objects.Add("<< /Length " + lines.Length + " >>\nstream\n" + lines + "endstream");
        }
        objects[1] = "<< /Type /Pages /Kids [" + kids + "] /Count " + pages + " >>";
        var body = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(body.Length);
            body.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
        }
        int xref = body.Length;
        body.Append("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
        foreach (int offset in offsets) body.Append(offset.ToString("D10") + " 00000 n \n");
        body.Append("trailer\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
        File.WriteAllBytes(path, Encoding.ASCII.GetBytes(body.ToString()));
    }

    static long MemoryMb()
    {
        using (var p = Process.GetCurrentProcess()) return p.WorkingSet64 / 1048576;
    }

    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    static void Shot(Form form, string path)
    {
        Application.DoEvents();
        using (var image = new Bitmap(form.Width, form.Height))
        {
            using (var g = Graphics.FromImage(image))
            {
                IntPtr hdc = g.GetHdc();
                PrintWindow(form.Handle, hdc, 2);
                g.ReleaseHdc(hdc);
            }
            image.Save(path, ImageFormat.Png);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        MainForm.Setup();
        Console.OutputEncoding = Encoding.UTF8;
        string dir = Path.Combine(Path.GetTempPath(), "pdfreader-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable("PDFREADER_DATA", Path.Combine(dir, "data"));
        try
        {
            string a = Path.Combine(dir, "ไฟล์ ก.pdf"), b = Path.Combine(dir, "b.pdf");
            TextPdf(a, 3);
            TextPdf(b, 2);
            Check(string.Join(",", Pdf.ParseRange("1,3,5-6,9-", 10)) == "0,2,4,5,8,9", "parse range");
            foreach (string bad in new[] { "", "0", "4", "3-1", "-", "x", "1-2-3" })
                Check(Throws(() => Pdf.ParseRange(bad, 3)), "reject range '" + bad + "'");
            string merged = Path.Combine(dir, "รวม.pdf"), cut = Path.Combine(dir, "cut.pdf");
            Pdf.Merge(new[] { a, b }, merged);
            Check(Pdf.PageCount(merged) == 5, "merge");
            Pdf.Extract(merged, "2-4", cut, null);
            Check(Pdf.PageCount(cut) == 3, "extract");
            string parts = Path.Combine(dir, "split");
            Directory.CreateDirectory(parts);
            Check(Pdf.Split(merged, parts, null) == 5 && Directory.GetFiles(parts, "*.pdf").Length == 5, "split");
            Check(Throws(() => Pdf.Merge(new[] { a, b }, a)) && Throws(() => Pdf.Extract(a, "1", a, null)) && Pdf.PageCount(a) == 3, "never overwrite a source");
            Check(Directory.GetFiles(dir, "*.tmp", SearchOption.AllDirectories).Length == 0, "no temp files left");

            string doc = Path.Combine(dir, "แก้ไข.pdf");
            TextPdf(doc, 4);
            Func<string> first = () =>
            {
                IntPtr handle = Pdf.Open(doc, null);
                try
                {
                    var words = new List<string>();
                    for (int i = 0; i < Pdf.PageCount(doc); i++) words.Add(Pdf.Text(handle, i).Split(' ')[1]);
                    return string.Join(",", words.ToArray());
                }
                finally { Pdf.Close(handle); }
            };
            Check(first() == "1,2,3,4", "read text");
            Pdf.Arrange(doc, "3,1,2,4");
            Check(first() == "3,1,2,4", "reorder pages");
            Check(Pdf.DeletePages(doc, "2") == 3 && first() == "3,2,4", "delete page");
            Check(Pdf.Insert(doc, b, "1", 1) == 4 && first() == "1,3,2,4", "insert page");
            Check(Pdf.Rotate(doc, "1", 90) == 4, "rotate page");
            for (int i = 0; i < 4; i++) Pdf.Undo(doc);
            Check(first() == "1,2,3,4" && Throws(() => Pdf.Undo(doc)), "undo back to the original");

            string edited = Path.Combine(dir, "ใหม่.pdf");
            byte[] original = File.ReadAllBytes(doc);
            Pdf.DeletePages(Draft.Ensure(doc), "1");
            Check(Draft.Exists(doc) && Pdf.PageCount(Draft.Current(doc)) == 3 && Convert.ToBase64String(File.ReadAllBytes(doc)) == Convert.ToBase64String(original), "edit goes to a working copy");
            Check(Throws(() => Draft.Commit(doc, doc)), "cannot save over the original");
            Draft.Commit(doc, edited);
            Check(Pdf.PageCount(edited) == 3 && !Draft.Exists(doc) && Pdf.PageCount(doc) == 4, "accept saves a new file");
            Pdf.DeletePages(Draft.Ensure(doc), "1");
            Draft.Discard(doc);
            Check(!Draft.Exists(doc) && Pdf.PageCount(doc) == 4, "cancel removes the copy");

            string joined = Path.Combine(dir, "ต่อกัน.pdf");
            using (var organizer = new OrganizerForm("x.pdf"))
            {
                organizer.Grid.Add(a, null);
                organizer.Grid.Add(b, null);
                organizer.Show();
                Application.DoEvents();
                organizer.Grid.Select_(4);
                organizer.Grid.MoveSelected(0);
                organizer.Grid.Rotate();
                organizer.Grid.Select_(1);
                organizer.Grid.Delete();
                organizer.Grid.Select_(0);
                if (args.Length > 0) Shot(organizer, Path.Combine(args[0], "organizer.png"));
                Pdf.Build(organizer.Grid.Items, joined);
                Check(Pdf.PageCount(joined) == 4 && Pdf.PageCount(a) == 3 && Pdf.PageCount(b) == 2, "merge in organizer keeps the sources");
                Check(Throws(() => Pdf.Build(organizer.Grid.Items, a)), "organizer refuses to overwrite a source");
            }

            // regressions found in review
            string taken = Path.Combine(dir, "taken.pdf");
            File.Copy(b, taken);
            Check(Throws(() => Pdf.Extract(a, "1", taken, null)) && Throws(() => Pdf.Merge(new[] { a, doc }, taken))
                && Throws(() => Pdf.Build(new[] { new PageItem { Source = a } }, taken)) && Pdf.PageCount(taken) == 2, "existing files are never overwritten");
            Draft.Ensure(doc);
            Check(Throws(() => Draft.Commit(doc, taken)) && Draft.Exists(doc), "a working copy cannot replace a file");
            File.SetLastWriteTimeUtc(doc, DateTime.UtcNow.AddMinutes(-5));
            Check(!Draft.Exists(doc) && Draft.Current(doc) == doc, "a stale working copy is ignored");
            Draft.Discard(doc);
            string heavy = Path.Combine(dir, "heavy.pdf"), rebuilt = Path.Combine(dir, "rebuilt.pdf");
            TextPdf(heavy, 40);
            var all = new List<PageItem>();
            for (int i = 0; i < 40; i++) all.Add(new PageItem { Source = heavy, Index = 39 - i });
            Pdf.Build(all, rebuilt);
            Check(new FileInfo(rebuilt).Length < new FileInfo(heavy).Length * 2, "organizer output does not balloon (" + new FileInfo(heavy).Length + " -> " + new FileInfo(rebuilt).Length + " bytes)");

            using (var form = new MainForm())
            {
                form.Show();
                form.OpenFile(doc);
                form.View.SetZoom(1.5f);
                form.View.GoToPage(1);
                Pdf.DeletePages(Draft.Ensure(doc), "4"); // what the MCP server does
                var wait = Stopwatch.StartNew();
                while (form.View.PageCount != 3 && wait.ElapsedMilliseconds < 5000) Application.DoEvents();
                Check(form.View.PageCount == 3 && form.View.CurrentPage == 1 && form.View.Zoom == 1.5f, "viewer reloads and keeps its place (" + wait.ElapsedMilliseconds + " ms)");
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "draft.png"));
                Draft.Discard(doc);
                wait.Restart();
                while (form.View.PageCount != 4 && wait.ElapsedMilliseconds < 5000) Application.DoEvents();
                Check(form.View.PageCount == 4, "viewer goes back to the original after cancel");
                form.Close();
            }

            using (var form = new MainForm())
            {
                form.Show();
                form.OpenFile(a);
                form.View.SetZoom(2f);
                form.View.GoToPage(2);
                form.OpenFile(b);
                Check(form.TabCount == 2 && form.View.PageCount == 2, "second file opens in a new tab");
                form.Activate(0);
                Check(form.View.PageCount == 3 && form.View.CurrentPage == 2 && form.View.Zoom == 2f, "a tab keeps its page and zoom");
                form.OpenFile(b);
                Check(form.TabCount == 2 && form.View.PageCount == 2, "opening an open file switches to it");
                form.CloseTab(0);
                Check(form.TabCount == 1 && form.View.PageCount == 2, "closing a background tab");
                form.OpenFile(doc);
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "tabs.png"));
                form.CloseTab(1);
                form.CloseTab(0);
                Check(form.TabCount == 0 && form.View.PageCount == 0, "closing the last tab");
                form.Close();
            }

            using (var form = new MainForm())
            {
                form.Show();
                form.OpenFile(doc);
                form.View.GoToPage(0);
                var side = form.Pages;
                if (!side.Visible) form.ToggleSidebar();
                Application.DoEvents();
                int before = form.View.State.Y;
                side.ScrollBy(100000);
                Check(form.View.State.Y == before && form.View.CurrentPage == 0, "scrolling the sidebar leaves the page where it is");
                side.Pick(2);
                Check(form.View.CurrentPage == 2, "clicking a thumbnail moves the page");
                form.View.GoToPage(0);
                Check(side.ScrollOffset == 0, "the sidebar follows the page when the page moves");
                form.View.GoToPage(1);
                for (int i = 0; i < 40; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "sidebar.png"));
                form.ToggleSidebar();
                Check(!side.Visible, "the sidebar can be hidden");
                form.ToggleSidebar();
                form.CloseTab(0);
                Check(!side.Visible, "no sidebar without a file");
                form.Close();
            }

            // ---- Thai text ----
            Check(ThaiText.Fix("\u0E01 \u0E49\u0E32") == "\u0E01\u0E49\u0E32", "no gap before a mark");
            Check(ThaiText.Fix("\u0E19\u0E4D\u0E49\u0E32") == "\u0E19\u0E49\u0E33" && ThaiText.Fix("\u0E17\u0E4D\u0E32") == "\u0E17\u0E33", "split sara am is joined");
            Check(ThaiText.Fix("\u0E17\u0E35\uF70A") == "\u0E17\u0E35\u0E48" && ThaiText.Fix("\u0E17\u0E48\u0E35") == "\u0E17\u0E35\u0E48", "old font codes and mark order");
            Check(ThaiText.Fix("\u0E21\u0E32 \u0E14\u0E35 abc") == "\u0E21\u0E32 \u0E14\u0E35 abc", "ordinary text is left alone");

            using (var form = new MainForm())
            {
                form.Show();
                form.OpenFile(doc);
                Application.DoEvents();
                form.View.SelectRange(0, 0, 3);
                Check(form.View.SelectedText() == "Page", "selected text");
                form.View.SelectRange(0, 3, 0);
                Check(form.View.SelectedText() == "Page", "selecting backwards");
                form.View.SelectPage(1);
                Check(form.View.SelectedText().Contains("Page 2 line 0"), "select a whole page");
                if (args.Length > 0) { form.View.GoToPage(1); Shot(form, Path.Combine(args[0], "selection.png")); }
                form.Close();
            }

            // ---- pictures, stamp, shrink, print ----
            var photoFiles = new List<string>();
            foreach (var size in new[] { new Size(1600, 1000), new Size(900, 1400) })
            {
                string photo = Path.Combine(dir, "photo" + (photoFiles.Count + 1) + ".jpg");
                using (var image = new Bitmap(size.Width, size.Height))
                {
                    var random = new Random(7);
                    using (var g = Graphics.FromImage(image))
                    {
                        g.Clear(Color.White);
                        for (int n = 0; n < 4000; n++)
                            using (var brush = new SolidBrush(Color.FromArgb(random.Next(256), random.Next(256), random.Next(256))))
                                g.FillRectangle(brush, random.Next(size.Width), random.Next(size.Height), 40, 40);
                    }
                    image.Save(photo, System.Drawing.Imaging.ImageFormat.Jpeg);
                }
                photoFiles.Add(photo);
            }
            string fromPhotos = Path.Combine(dir, "photos.pdf");
            ImagePdf.FromPhotos(photoFiles, fromPhotos);
            Check(Pdf.PageCount(fromPhotos) == 2, "photos become pages");

            IntPtr picture = Pdf.Open(fromPhotos, null);
            string small = Path.Combine(dir, "small.pdf");
            long limit = new FileInfo(fromPhotos).Length / 2;
            long made = ImagePdf.Shrink(picture, small, limit);
            Check(made > 0 && made <= limit && Pdf.PageCount(small) == 2, "shrink stays under the limit (" + made + " <= " + limit + ")");
            string impossible = Path.Combine(dir, "impossible.pdf");
            Check(ImagePdf.Shrink(picture, impossible, 2000) == 0 && !File.Exists(impossible), "an impossible limit writes nothing");
            Pdf.Close(picture);

            IntPtr plain = Pdf.Open(doc, null);
            string printed = Path.Combine(dir, "printed.pdf");
            using (var job = new System.Drawing.Printing.PrintDocument())
            {
                job.PrinterSettings.PrinterName = "Microsoft Print to PDF";
                if (job.PrinterSettings.IsValid)
                {
                    job.PrinterSettings.PrintToFile = true;
                    job.PrinterSettings.PrintFileName = printed;
                    job.PrintController = new System.Drawing.Printing.StandardPrintController();
                    Printing.Run(job, plain, 1, 2);
                    for (int i = 0; i < 100 && !(File.Exists(printed) && new FileInfo(printed).Length > 0); i++) System.Threading.Thread.Sleep(100);
                    System.Threading.Thread.Sleep(1500);
                    Check(Pdf.PageCount(printed) == 2, "printing pages 2-3 to a PDF printer");
                }
                else Console.WriteLine("SKIP printing: no PDF printer");
            }
            Pdf.Close(plain);

            Check(AiTasks.Prompt(1, doc).Contains("-ocr.docx"), "AI request names its output file");
            if (args.Length > 0)
                using (var form = new AiForm(0, doc)) { form.Show(); Application.DoEvents(); Shot(form, Path.Combine(args[0], "ai.png")); }

            // ---- split by range ----
            string five = Path.Combine(dir, "range.pdf");
            Pdf.Merge(new List<string> { doc, doc }, five);
            int total = Pdf.PageCount(five);
            Check(RangeSplit.Rest("1-3,5", 8) == "4,6,7,8", "the pages that are left");
            string picked = Path.Combine(dir, "picked.pdf");
            string left = RangeSplit.Save(five, "1-3,5", picked, true, null);
            Check(Pdf.PageCount(picked) == 4 && left != null && Pdf.PageCount(left) == total - 4 && Pdf.PageCount(five) == total, "split into picked and remaining pages");
            Check(Throws(() => RangeSplit.Save(five, "1-" + total, Path.Combine(dir, "all.pdf"), true, null)) && !File.Exists(Path.Combine(dir, "all.pdf")), "nothing left over means nothing written");

            // ---- AI limits ----
            string word = Path.Combine(dir, "text.docx");
            Docx.Save("<h1>หัวข้อ</h1><p>a <b>bold</b> &amp; &lt;x&gt; \u0001</p><ul><li>one</li></ul><table><tr><th>A</th><th>B</th></tr><tr><td>1</td></tr></table>", word);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(word))
            {
                var xml = new System.Xml.XmlDocument();
                using (var part = zip.GetEntry("word/document.xml").Open()) xml.Load(part);
                string words = xml.InnerText;
                Check(words.Contains("หัวข้อ") && words.Contains("& <x>") && words.Contains("\u2022 one") && xml.OuterXml.Split(new[] { "<w:tc>" }, StringSplitOptions.None).Length == 5, "a Word file keeps headings, text, lists and tables");
                foreach (var entry in zip.Entries) using (var part = entry.Open()) new System.Xml.XmlDocument().Load(part);
            }
            Check(Throws(() => Docx.Save("again", word)), "a Word file never overwrites");
            if (args.Length > 0) File.Copy(word, Path.Combine(args[0], "text.docx"), true);
            var table = Xlsx.Parse("a,b\r\n\"x,\"\"y\"\"\",\"1,234.50\"\n");
            Check(table.Count == 2 && table[1][0] == "x,\"y\"" && table[1][1] == "1,234.50", "CSV with quotes and commas is read");
            double amount;
            Check(Xlsx.IsAmount("1,234.50", out amount) && amount == 1234.5 && !Xlsx.IsAmount("0105561234567", out amount) && !Xlsx.IsAmount("1105561234567", out amount) && !Xlsx.IsAmount("12/01/2026", out amount), "amounts are numbers, tax IDs and dates stay text");
            Check(Xlsx.SafeCsv("n\n=1+1\n-5\n").Contains("'=1+1") && !Xlsx.SafeCsv("n\n-5\n").Contains("'"), "a CSV cell cannot run as a formula");
            string excel = Path.Combine(dir, "table.xlsx");
            Xlsx.Save("ชื่อบริษัท,เลขผู้เสียภาษี,รายจ่าย\nบริษัท ก จำกัด,0105561234567,\"1,500.00\"\n=HYPERLINK(\"x\"),,2000\n", excel);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(excel))
            {
                var xml = new System.Xml.XmlDocument();
                using (var part = zip.GetEntry("xl/worksheets/sheet1.xml").Open()) xml.Load(part);
                Check(xml.OuterXml.Contains("<v>1500</v>") && xml.InnerText.Contains("0105561234567") && !xml.OuterXml.Contains("<f>"), "an Excel file keeps IDs as text and amounts as numbers");
                foreach (var entry in zip.Entries) using (var part = entry.Open()) new System.Xml.XmlDocument().Load(part);
            }
            Check(Throws(() => Xlsx.Save("a", excel)), "an Excel file never overwrites");
            Check(Xlsx.SafeCsv("n\n\"x;=1+1\"\n").Contains("\"x;'=1+1\""), "a formula behind another separator is defused");
            string tricky = Xlsx.SafeCsv("n\n\"a;\n=1\"\n\"b;\"\"=2\"\n\" =3\"\n\"c\t=4\"\n");
            bool live = false;
            foreach (string piece in tricky.Split(';', '\t', '\n'))
                if (piece.TrimStart(' ', '"', '\r').StartsWith("=")) live = true;
            Check(!live, "no split of the CSV starts a formula");
            string fence = Path.Combine(dir, "fence"), away = Path.Combine(dir, "away");
            Directory.CreateDirectory(fence);
            Directory.CreateDirectory(away);
            using (var link = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c mklink /J \"" + Path.Combine(fence, "door") + "\" \"" + away + "\"") { UseShellExecute = false, CreateNoWindow = true })) link.WaitForExit();
            Check(Directory.Exists(Path.Combine(fence, "door")) && Throws(() => Guardrail.Check(Path.Combine(fence, "door", "x.txt"), fence)), "a junction cannot lead out of the task folder");
            Check(!Throws(() => Guardrail.Check(Path.Combine(fence, "new", "x.txt"), fence)), "new files inside the task folder are allowed");
            Directory.Delete(Path.Combine(fence, "door"));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Check(Throws(() => Guardrail.Check(@"\\192.0.2.1\share\x.pdf", fence)) && watch.ElapsedMilliseconds < 1000, "a network path is refused without contacting the server");
            if (args.Length > 0) File.Copy(excel, Path.Combine(args[0], "table.xlsx"), true);
            string request = AiTasks.TablePrompt(doc, "Name\r\nAmount, Date", false, false);
            Check(request.Contains("- Name") && request.Contains("- Date") && request.Contains("-data.xlsx") && AiForm.Arguments(AiTasks.Table, "c.json").Contains("save_text"), "the table request lists the columns asked for");
            string shown = AiTasks.TablePrompt(doc, "Date", false, false, false, "11/2/66");
            Check(shown.Contains("11/2/66") && !AiTasks.TablePrompt(doc, "Date", false, false).Contains("11/2/66"), "an example row goes into the request only when given");
            Check(AiTasks.TablePrompt(doc, "Date", false, false, true).Contains("one row") || AiTasks.TablePrompt(doc, "Date", false, false, true).Contains("หนึ่งแถว"), "a statement can be read line by line");
            if (args.Length > 0)
                using (var form = new MainForm())
                {
                    form.Show();
                    form.OpenFile(doc);
                    var menus = new[] { form.ToolsMenu(), form.AiMenu() };
                    for (int i = 0; i < menus.Length; i++)
                    {
                        menus[i].Show(form, new Point(0, 0));
                        Application.DoEvents();
                        using (var image = new Bitmap(menus[i].Width, menus[i].Height))
                        {
                            menus[i].DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                            image.Save(Path.Combine(args[0], "menu" + i + ".png"));
                        }
                        menus[i].Close();
                    }
                }
            if (args.Length > 0)
                using (var form = new AiForm(AiTasks.Table, doc)) { form.Show(); Application.DoEvents(); Shot(form, Path.Combine(args[0], "table-form.png")); }
            string marked = Path.Combine(dir, "from-web.pdf");
            File.Copy(doc, marked);
            Check(!SafeView.FromInternet(marked), "a local file carries no internet mark");
            using (var mark = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c (echo [ZoneTransfer]& echo ZoneId=3)> \"" + marked + ":Zone.Identifier\"") { UseShellExecute = false, CreateNoWindow = true })) mark.WaitForExit();
            Check(SafeView.FromInternet(marked), "a downloaded file is recognised");
            Check(SafeView.Unchecked(marked), "it is not cleared before being asked about");
            string odd = Path.Combine(dir, "odd-mark.pdf");
            File.Copy(doc, odd);
            using (var mark = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c (echo something else)> \"" + odd + ":Zone.Identifier\"") { UseShellExecute = false, CreateNoWindow = true })) mark.WaitForExit();
            Check(SafeView.FromInternet(odd), "an unreadable mark counts as from the internet");
            using (var mark = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c (echo [ZoneTransfer]& echo ZoneId=0& echo ZoneId=3)> \"" + odd + ":Zone.Identifier\"") { UseShellExecute = false, CreateNoWindow = true })) mark.WaitForExit();
            Check(SafeView.FromInternet(odd), "two different zones count as from the internet");
            using (var mark = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c (echo [ZoneTransfer]& echo ZoneId=2)> \"" + odd + ":Zone.Identifier\"") { UseShellExecute = false, CreateNoWindow = true })) mark.WaitForExit();
            Check(!SafeView.FromInternet(odd), "a trusted-site mark is not asked about");
            Check(SafeView.Remembered(marked) == null, "not asked about yet");
            SafeView.Remember(marked, true);
            Check(SafeView.Remembered(marked) == true, "the answer is remembered");
            File.AppendAllText(marked, " ");
            Check(SafeView.Remembered(marked) == null, "a changed file is asked about again");
            // Windows itself must stop the restricted process from writing into an ordinary folder
            string probe = Path.Combine(dir, "probe.txt"), cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            System.Diagnostics.Process.GetProcessById(SafeView.Launch(cmd, "/c ping -n 3 127.0.0.1 >nul & echo x> \"" + probe + "\"")).WaitForExit(20000);
            Check(!File.Exists(probe), "the restricted process cannot write the person's files");
            string allowed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow\sildf-probe.txt");
            System.Diagnostics.Process.GetProcessById(SafeView.Launch(cmd, "/c ping -n 3 127.0.0.1 >nul & echo x> \"" + allowed + "\"")).WaitForExit(20000);
            Check(File.Exists(allowed), "it did run, and can write only the low folder");
            File.Delete(allowed);
            var ended = new System.Threading.ManualResetEvent(false);
            int exit = 0;
            SafeView.Launch(cmd, "/c exit " + SafeView.AskToTrust, code => { exit = code; ended.Set(); });
            Check(ended.WaitOne(20000) && exit == SafeView.AskToTrust, "the request to trust reaches the normal program");
            Check(!AiForm.Arguments(0, "c.json").Contains("save_text") && AiForm.Arguments(1, "c.json").Contains("save_text") && AiForm.Arguments(2, "c.json").Contains("--strict-mcp-config"), "AI tasks get only what they need");
            Check(Throws(() => Guardrail.Check(@"C:\other\x.pdf", dir)) && Throws(() => Guardrail.Check(@"\\host\share\x.pdf", null)) && Throws(() => Guardrail.Check(dir + @"-next\x.pdf", dir)), "paths outside the chosen folder are refused");
            Guardrail.Check(Path.Combine(dir, "x.pdf"), dir);

            Check(ThaiText.Fix("exam\uFFFEple") == "example", "hyphen mark removed");
            if (args.Length > 0)
                using (var form = new SplitRangeForm(20)) { form.Show(); Application.DoEvents(); Shot(form, Path.Combine(args[0], "range.png")); }
            if (args.Length > 0)
                using (var form = new MainForm())
                {
                    form.Show();
                    form.OpenFile(doc);
                    form.Width = form.MinimumSize.Width;
                    Application.DoEvents();
                    Shot(form, Path.Combine(args[0], "narrow.png"));
                    form.Close();
                }

            // ---- a filled form field must be seen, and survive copying ----
            string formPdf = Path.Combine(dir, "form.pdf");
            WriteForm(formPdf);
            IntPtr filled = Pdf.Open(formPdf, null);
            using (var image = ImagePdf.Render(filled, 0, 72)) Check(Dark(image) > 500, "a filled form field is drawn");
            Pdf.Close(filled);
            string formCopy = Path.Combine(dir, "form-copy.pdf");
            Pdf.Merge(new List<string> { formPdf }, formCopy);
            filled = Pdf.Open(formCopy, null);
            using (var image = ImagePdf.Render(filled, 0, 72)) Check(Dark(image) > 500, "the value survives copying pages");
            Pdf.Close(filled);

            // ---- search, contents, links, resume ----
            string book = Path.Combine(dir, "book.pdf");
            WriteBook(book);
            using (var form = new MainForm())
            {
                form.Show();
                form.OpenFile(book);
                Application.DoEvents();
                var view = form.View;
                Check(view.FindNext("apple") && view.MatchNumber == 1, "first match");
                for (int i = 0; i < 50 && !view.CountComplete; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                Check(view.CountComplete && view.MatchCount == 4, "matches counted over the whole file (" + view.MatchCount + ")");
                Check(view.FindNext("apple") && view.MatchNumber == 2 && view.FindNext("apple") && view.MatchNumber == 3, "next walks forward");
                Check(view.FindPrevious("apple") && view.MatchNumber == 2, "previous walks back");
                view.FindPrevious("apple");
                Check(view.FindPrevious("apple") && view.MatchNumber == 4, "previous wraps to the last");
                Check(view.FindNext("apple") && view.MatchNumber == 1, "next wraps to the first");
                Check(!view.FindNext("zebra") && view.MatchCount == 0, "nothing found");

                Check(form.Pages.OutlineCount == 2, "table of contents read");
                view.GoToPage(0);
                form.Pages.ShowContents(true);
                form.Pages.PickContents(1);
                Check(view.CurrentPage == 2, "a contents line jumps to its page");
                if (args.Length > 0) { view.FindNext("apple"); form.SearchText = ""; Shot(form, Path.Combine(args[0], "contents.png")); }
                view.GoBack();
                Check(view.CurrentPage == 0, "back returns");
                view.GoToPage(1);
                form.CloseTab(0);
                form.ReopenClosed();
                Check(form.TabCount == 1 && form.View.CurrentPage == 1, "reopened tab resumes on the same page");
                form.ToggleNight();
                Application.DoEvents();
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "night.png"));
                form.ToggleNight();
                form.ToggleFullScreen();
                Application.DoEvents();
                Check(!form.Pages.Visible, "full screen hides the panels");
                form.ToggleFullScreen();
                form.View.GoToPage(0);
                form.CloseTab(0);
                form.Close();
            }
            Check(PageView.IsWeb("https://example.com/a") && !PageView.IsWeb("file:///C:/Windows/notepad.exe") && !PageView.IsWeb("C:\\x.exe"), "only web links may be opened");

            string config = Path.Combine(dir, "claude_desktop_config.json");
            File.WriteAllText(config, "{\"preferences\":{\"theme\":\"dark\",\"ชื่อ\":\"ค่าเดิม\"},\"mcpServers\":{\"other\":{\"command\":\"x.exe\",\"args\":[\"a\",2]}}}");
            Connect.SetServer(config, @"C:\a b\SilDF-mcp.exe");
            string after = File.ReadAllText(config);
            Check(Connect.HasServer(config, @"C:\a b\SilDF-mcp.exe") && after.Contains("\"other\"") && after.Contains("x.exe") && after.Contains("\"dark\""), "connecting keeps other settings");
            Check(File.Exists(config + ".before-pdf-reader"), "the old settings file is kept");
            Connect.SetServer(config, null);
            Check(!File.ReadAllText(config).Contains("SilDF-mcp") && File.ReadAllText(config).Contains("x.exe"), "disconnecting removes only ours");
            File.WriteAllText(config, "{ not json");
            Check(Throws(() => Connect.SetServer(config, "y.exe")) && File.ReadAllText(config) == "{ not json", "a broken settings file is left alone");
            using (var form = new ConnectForm())
            {
                form.Show();
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "connect.png"));
            }

            string big = Path.Combine(dir, "ตัวอย่าง 300 หน้า.pdf");
            TextPdf(big, 300);
            using (var form = new MainForm())
            {
                form.Show();
                Application.DoEvents();
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "welcome.png"));
                var timer = Stopwatch.StartNew();
                form.OpenFile(big);
                form.View.Update();
                Console.WriteLine("open + first paint " + timer.ElapsedMilliseconds + " ms, memory " + MemoryMb() + " MB");
                form.SearchText = "needle";
                form.FindNext();
                Application.DoEvents();
                Check(form.View.HitPage == 2 && form.View.CurrentPage == 2, "search jumps to page 3");
                form.SearchText = "";
                if (args.Length > 0) Shot(form, Path.Combine(args[0], "reading.png"));
                timer.Restart();
                for (int i = 0; i < 300; i += 3) { form.View.GoToPage(i); form.View.Update(); }
                Console.WriteLine("100 jumps " + timer.ElapsedMilliseconds + " ms, tiles " + form.View.CachedTiles + ", memory " + MemoryMb() + " MB");
                foreach (float zoom in new[] { 2f, 4f, 0.25f, 1f })
                {
                    form.View.SetZoom(zoom);
                    form.View.Update();
                    Console.WriteLine("zoom " + zoom + " tiles " + form.View.CachedTiles + ", memory " + MemoryMb() + " MB");
                }
                form.View.GoToPage(119);
                Check(form.View.CurrentPage == 119, "go to page 120");
                form.View.FitWidth();
                form.View.Update();
                float narrow = form.View.Zoom;
                form.ToggleSidebar(); // more room, so fitting gives a bigger page
                form.View.FitWidth();
                Check(form.View.Zoom > narrow && narrow > 0.5f, "fit width");
                form.ToggleSidebar();
                form.Close(); // releases the open document
            }
        }
        finally { Directory.Delete(dir, true); }
        Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
        return failed;
    }
}
