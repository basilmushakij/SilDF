using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

// Thin wrapper over pdfium.dll. PDFium is not thread-safe: call from the UI thread only.
static class Native
{
    const string Dll = "pdfium.dll";
    const CallingConvention C = CallingConvention.Cdecl;

    [DllImport(Dll, CallingConvention = C)] public static extern void FPDF_InitLibrary();
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDF_LoadCustomDocument(IntPtr fileAccess, byte[] utf8Password);
    [UnmanagedFunctionPointer(C)] public delegate int GetBlock(IntPtr param, uint position, IntPtr buffer, uint size);
    [StructLayout(LayoutKind.Sequential)] public struct FileAccess_ { public uint Length; public IntPtr Read; public IntPtr Param; }
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDFPage_Delete(IntPtr doc, int index);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFPage_GetRotation(IntPtr page);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDFPage_SetRotation(IntPtr page, int quarterTurns);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_CountChars(IntPtr textPage);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_GetText(IntPtr textPage, int start, int count, byte[] utf16Result);
    [DllImport(Dll, CallingConvention = C)] public static extern uint FPDF_GetLastError();
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDF_CloseDocument(IntPtr doc);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDF_GetPageCount(IntPtr doc);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDF_GetPageSizeByIndex(IntPtr doc, int index, out double width, out double height);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDF_LoadPage(IntPtr doc, int index);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDF_ClosePage(IntPtr page);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFBitmap_CreateEx(int width, int height, int format, IntPtr firstScan, int stride);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDFBitmap_Destroy(IntPtr bitmap);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int x, int y, int w, int h, int rotate, int flags);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDF_PageToDevice(IntPtr page, int x, int y, int w, int h, int rotate, double px, double py, out int dx, out int dy);

    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFText_LoadPage(IntPtr page);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_GetCharIndexAtPos(IntPtr textPage, double x, double y, double xTolerance, double yTolerance);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDF_DeviceToPage(IntPtr page, int x, int y, int w, int h, int rotate, int dx, int dy, out double px, out double py);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDF_RenderPage(IntPtr dc, IntPtr page, int x, int y, int w, int h, int rotate, int flags);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDFText_ClosePage(IntPtr textPage);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFText_FindStart(IntPtr textPage, byte[] utf16Needle, uint flags, int start);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_FindNext(IntPtr handle);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_GetSchResultIndex(IntPtr handle);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_GetSchCount(IntPtr handle);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDFText_FindClose(IntPtr handle);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_CountRects(IntPtr textPage, int start, int count);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFText_GetRect(IntPtr textPage, int index, out double left, out double top, out double right, out double bottom);

    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDF_CreateNewDocument();
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDF_GetFormType(IntPtr doc);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFBookmark_GetFirstChild(IntPtr doc, IntPtr bookmark);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFBookmark_GetNextSibling(IntPtr doc, IntPtr bookmark);
    [DllImport(Dll, CallingConvention = C)] public static extern uint FPDFBookmark_GetTitle(IntPtr bookmark, byte[] buffer, uint length);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFBookmark_GetDest(IntPtr doc, IntPtr bookmark);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFBookmark_GetAction(IntPtr bookmark);
    [DllImport(Dll, CallingConvention = C)] public static extern uint FPDFAction_GetType(IntPtr action);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFAction_GetDest(IntPtr doc, IntPtr action);
    [DllImport(Dll, CallingConvention = C)] public static extern uint FPDFAction_GetURIPath(IntPtr doc, IntPtr action, byte[] buffer, uint length);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFDest_GetDestPageIndex(IntPtr doc, IntPtr dest);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFLink_GetLinkAtPoint(IntPtr page, double x, double y);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFLink_GetDest(IntPtr doc, IntPtr link);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFLink_GetAction(IntPtr link);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFPage_Flatten(IntPtr page, int flags);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFPage_New(IntPtr doc, int index, double width, double height);
    [DllImport(Dll, CallingConvention = C)] public static extern IntPtr FPDFPageObj_NewImageObj(IntPtr doc);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFImageObj_LoadJpegFileInline(IntPtr pages, int count, IntPtr image, ref FileAccess_ file);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFImageObj_SetMatrix(IntPtr image, double a, double b, double c, double d, double e, double f);
    [DllImport(Dll, CallingConvention = C)] public static extern void FPDFPage_InsertObject(IntPtr page, IntPtr pageObject);
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDFPage_GenerateContent(IntPtr page);
    [DllImport(Dll, CallingConvention = C, CharSet = CharSet.Ansi)] public static extern int FPDF_ImportPages(IntPtr dest, IntPtr src, string pageRange, int insertAt);

    [UnmanagedFunctionPointer(C)] public delegate int WriteBlock(IntPtr self, IntPtr data, uint size);
    [StructLayout(LayoutKind.Sequential)] public struct FileWrite { public int Version; public IntPtr Write; }
    [DllImport(Dll, CallingConvention = C)] public static extern int FPDF_SaveAsCopy(IntPtr doc, ref FileWrite writer, uint flags);
}

public class PasswordRequiredException : Exception
{
    public PasswordRequiredException() : base(L.T("ไฟล์นี้ต้องใช้รหัสผ่าน (หรือรหัสไม่ถูกต้อง)", "This file needs a password (or the password is wrong)")) { }
}

// One page of the file being assembled in the page organizer.
public class PageItem
{
    public string Source, Password;
    public int Index, Turns; // zero-based page, extra clockwise quarter turns
}

// Edits never touch the original: they go to a working copy until the user saves it
// as a new file (Commit) or throws it away (Discard).
public static class Draft
{
    public static string PathFor(string original)
    {
        string name = Path.GetFileNameWithoutExtension(original);
        if (name.Length > 60) name = name.Substring(0, 60); // stay inside Windows' path limit
        return Path.Combine(Pdf.DataDir, "drafts", Pdf.Key(original), name + ".pdf");
    }

    static string Stamp(string file)
    {
        var info = new FileInfo(file);
        return info.Exists ? info.LastWriteTimeUtc.Ticks + ":" + info.Length : "";
    }

    static string Note(string original) { return Path.Combine(Path.GetDirectoryName(PathFor(original)), "source.txt"); }

    // A copy made from a different version of the original is stale and is not used.
    public static bool Exists(string original)
    {
        return File.Exists(PathFor(original)) && File.Exists(Note(original)) && File.ReadAllText(Note(original)) == Stamp(original);
    }

    public static string Current(string original) { return Exists(original) ? PathFor(original) : original; }

    // Held by whoever creates, edits, saves or drops a working copy (viewer and MCP server).
    public static IDisposable Lock(string original) { return new Held("Local\\PdfReader.draft." + Pdf.Key(original)); }

    sealed class Held : IDisposable
    {
        readonly System.Threading.Mutex mutex;
        public Held(string name)
        {
            mutex = new System.Threading.Mutex(false, name);
            try
            {
                if (!mutex.WaitOne(15000)) throw new IOException(L.T("ไฟล์กำลังถูกแก้ไขอยู่ ลองใหม่อีกครั้ง", "The file is being edited, try again"));
            }
            catch (System.Threading.AbandonedMutexException) { }
        }
        public void Dispose()
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }

    // Keeps an unusable copy out of the way without destroying it.
    public static void SetAside(string original)
    {
        using (Lock(original))
        {
            string draft = PathFor(original);
            if (!File.Exists(draft)) return;
            File.Move(draft, draft + "." + DateTime.UtcNow.Ticks + ".old");
            Pdf.ForgetBackups(draft);
        }
    }

    public static string Ensure(string original)
    {
        using (Lock(original))
        {
            string draft = PathFor(original);
            if (Exists(original)) return draft;
            Directory.CreateDirectory(Path.GetDirectoryName(draft));
            SetAside(original);
            string temp = draft + ".tmp";
            File.Copy(original, temp, true);
            File.SetAttributes(temp, FileAttributes.Normal);
            File.WriteAllText(Note(original), Stamp(original));
            File.Move(temp, draft);
            return draft;
        }
    }

    public static void Commit(string original, string output)
    {
        using (Lock(original))
        {
            if (!Exists(original)) throw new InvalidOperationException(L.T("ไม่มีฉบับแก้ไขให้บันทึก", "There is no draft to save"));
            Pdf.RefuseExisting(output);
            File.Copy(PathFor(original), output, false);
            Discard(original);
        }
    }

    public static void Discard(string original)
    {
        using (Lock(original))
        {
            string draft = PathFor(original);
            if (File.Exists(draft))
            {
                Pdf.ForgetBackups(draft);
                File.Delete(draft);
            }
        }
    }
}

public static class Pdf
{
    static bool ready;
    // PDFium reads from the buffer for as long as the document is open
    static readonly Dictionary<IntPtr, Source> sources = new Dictionary<IntPtr, Source>(); // released on Close

    // Small files shared between the viewer and the MCP server.
    public static string DataDir
    {
        get
        {
            string dir = Environment.GetEnvironmentVariable("PDFREADER_DATA");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PdfReader");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    internal static void Init()
    {
        if (ready) return;
        Native.FPDF_InitLibrary();
        ready = true;
    }

    static byte[] Utf8(string s) { return s == null ? null : Encoding.UTF8.GetBytes(s + "\0"); }

    // PDFium asks for the bytes it needs. Sharing lets others replace the file while it is on screen.
    sealed class Source : IDisposable
    {
        readonly FileStream stream;
        readonly Native.GetBlock read; // kept alive as long as PDFium may call it
        public readonly IntPtr Access;
        byte[] chunk = new byte[64 * 1024];

        public Source(string path)
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > uint.MaxValue)
            {
                stream.Dispose();
                throw new IOException(L.T("ไฟล์ใหญ่เกิน 4 GB เปิดไม่ได้", "Files over 4 GB cannot be opened"));
            }
            read = Read;
            var access = new Native.FileAccess_ { Length = (uint)stream.Length, Read = Marshal.GetFunctionPointerForDelegate(read) };
            Access = Marshal.AllocHGlobal(Marshal.SizeOf(access));
            Marshal.StructureToPtr(access, Access, false);
        }

        int Read(IntPtr param, uint position, IntPtr buffer, uint size)
        {
            try
            {
                if (chunk.Length < size) chunk = new byte[size];
                stream.Position = position;
                for (int done = 0; done < size; )
                {
                    int got = stream.Read(chunk, done, (int)size - done);
                    if (got <= 0) return 0;
                    done += got;
                }
                Marshal.Copy(chunk, 0, buffer, (int)size);
                return 1;
            }
            catch (Exception) { return 0; } // must not throw into native code
        }

        public void Dispose()
        {
            stream.Dispose();
            Marshal.FreeHGlobal(Access);
        }
    }

    public static IntPtr Open(string path, string password)
    {
        Init();
        if (!File.Exists(path)) throw new FileNotFoundException(L.T("ไม่พบไฟล์: ", "File not found: ") + path);
        var source = new Source(path);
        IntPtr doc = Native.FPDF_LoadCustomDocument(source.Access, Utf8(password));
        if (doc != IntPtr.Zero)
        {
            sources[doc] = source;
            return doc;
        }
        uint error = Native.FPDF_GetLastError();
        source.Dispose();
        if (error == 4) throw new PasswordRequiredException();
        throw new IOException(L.T("เปิดไฟล์ไม่ได้ (ไม่ใช่ PDF หรือไฟล์เสีย): ", "Cannot open the file (not a PDF, or damaged): ") + Path.GetFileName(path));
    }

    public static int Count(IntPtr doc) { return Native.FPDF_GetPageCount(doc); }

    public static void Close(IntPtr doc)
    {
        Native.FPDF_CloseDocument(doc);
        Source source;
        if (sources.TryGetValue(doc, out source))
        {
            source.Dispose();
            sources.Remove(doc);
        }
    }

    public static int PageCount(string path)
    {
        IntPtr doc = Open(path, null);
        try { return Native.FPDF_GetPageCount(doc); }
        finally { Close(doc); }
    }

    // "1,3,5-10,12-" -> zero-based page numbers in the order written.
    public static List<int> ParseRange(string text, int pageCount)
    {
        var pages = new List<int>();
        foreach (string raw in (text ?? "").Split(','))
        {
            string part = raw.Trim();
            if (part.Length == 0) continue;
            int dash = part.IndexOf('-');
            int from, to;
            bool ok;
            if (dash < 0)
            {
                ok = int.TryParse(part, out from);
                to = from;
            }
            else
            {
                string a = part.Substring(0, dash).Trim(), b = part.Substring(dash + 1).Trim();
                from = 1;
                to = pageCount;
                ok = (a.Length > 0 || b.Length > 0)
                    && (a.Length == 0 || int.TryParse(a, out from))
                    && (b.Length == 0 || int.TryParse(b, out to));
            }
            if (!ok || from < 1 || to > pageCount || from > to)
                throw new ArgumentException(L.T("ช่วงหน้าไม่ถูกต้อง: \"", "Invalid page range: \"") + part + L.T("\" (ไฟล์มี ", "\" (the file has ") + pageCount + L.T(" หน้า)", " pages)"));
            for (int p = from; p <= to; p++) pages.Add(p - 1);
        }
        if (pages.Count == 0) throw new ArgumentException(L.T("ยังไม่ได้ระบุหน้า", "No pages given"));
        return pages;
    }

    // A page as it should be seen. What was typed into a form is only drawn once it is made part of
    // the page, which happens here in memory; the file on disk is not changed.
    public static IntPtr Shown(IntPtr doc, int index)
    {
        IntPtr page = Native.FPDF_LoadPage(doc, index);
        if (page == IntPtr.Zero || Native.FPDF_GetFormType(doc) == 0) return page;
        if (Native.FPDFPage_Flatten(page, 0) != 1) return page;
        Native.FPDF_ClosePage(page);
        return Native.FPDF_LoadPage(doc, index);
    }

    static void Import(IntPtr dest, IntPtr src, string range)
    {
        // copied pages lose the form they belonged to, so fix the values onto them first
        if (Native.FPDF_GetFormType(src) != 0)
            for (int i = 0, n = Native.FPDF_GetPageCount(src); i < n; i++)
            {
                IntPtr page = Shown(src, i);
                if (page != IntPtr.Zero) Native.FPDF_ClosePage(page);
            }
        if (Native.FPDF_ImportPages(dest, src, range, Native.FPDF_GetPageCount(dest)) == 0)
            throw new IOException(L.T("คัดลอกหน้าไม่สำเร็จ", "Could not copy the pages"));
    }

    // The one rule for new files: nothing that already exists is ever replaced.
    public static void RefuseExisting(string output)
    {
        if (File.Exists(output) || Directory.Exists(output))
            throw new IOException(L.T("มีไฟล์ชื่อนี้อยู่แล้ว กรุณาตั้งชื่อใหม่ (โปรแกรมไม่เขียนทับไฟล์เดิม)", "That name is taken. Choose another (existing files are never overwritten)"));
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, EntryPoint = "StrCmpLogicalW")]
    static extern int NaturalCompare(string a, string b);
    public static int ByName(string a, string b) { return NaturalCompare(a, b); }

    public static string FreeName(string folder, string name)
    {
        string path = Path.Combine(folder, name), stem = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
        for (int i = 2; File.Exists(path) || Directory.Exists(path); i++) path = Path.Combine(folder, stem + " (" + i + ")" + ext);
        return path;
    }

    // Writes to a temp file first. 'replace' is only for the working copy.
    internal static void Save(IntPtr doc, string path, bool replace = false)
    {
        if (!replace) RefuseExisting(path);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Exception failure = null;
            using (var stream = new FileStream(temp, FileMode.CreateNew))
            {
                Native.WriteBlock write = (self, data, size) =>
                {
                    try
                    {
                        var buffer = new byte[size];
                        Marshal.Copy(data, buffer, 0, (int)size);
                        stream.Write(buffer, 0, buffer.Length);
                        return 1;
                    }
                    catch (Exception e) { failure = e; return 0; }
                };
                var writer = new Native.FileWrite { Version = 1, Write = Marshal.GetFunctionPointerForDelegate(write) };
                int ok = Native.FPDF_SaveAsCopy(doc, ref writer, 0);
                GC.KeepAlive(write);
                if (ok == 0 || failure != null) throw new IOException(L.T("บันทึกไฟล์ไม่สำเร็จ", "Could not save the file"), failure);
            }
            if (replace && File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path); // fails if the name has been taken meanwhile
        }
        finally { if (File.Exists(temp) && (!replace || File.Exists(path))) File.Delete(temp); }
    }

    public static bool SamePath(string a, string b)
    {
        return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }

    static void RefuseOverwrite(string output, IEnumerable<string> inputs)
    {
        foreach (string input in inputs)
            if (SamePath(input, output)) throw new IOException(L.T("ห้ามบันทึกทับไฟล์ต้นฉบับ กรุณาตั้งชื่อใหม่", "The original cannot be overwritten. Choose another name"));
    }

    public static void Merge(IList<string> inputs, string output)
    {
        Init();
        RefuseOverwrite(output, inputs);
        IntPtr dest = Native.FPDF_CreateNewDocument();
        var sources = new List<IntPtr>(); // kept open until the result is saved
        try
        {
            foreach (string input in inputs)
            {
                IntPtr src = Open(input, null);
                sources.Add(src);
                Import(dest, src, null);
            }
            Save(dest, output);
        }
        finally
        {
            Close(dest);
            foreach (IntPtr src in sources) Close(src);
        }
    }

    public static void Extract(string input, string range, string output, string password)
    {
        RefuseOverwrite(output, new[] { input });
        IntPtr src = Open(input, password);
        IntPtr dest = Native.FPDF_CreateNewDocument();
        try
        {
            var numbers = new List<string>();
            foreach (int p in ParseRange(range, Native.FPDF_GetPageCount(src))) numbers.Add((p + 1).ToString());
            Import(dest, src, string.Join(",", numbers.ToArray()));
            Save(dest, output);
        }
        finally { Close(dest); Close(src); }
    }

    public static string Text(IntPtr doc, int index)
    {
        IntPtr page = Pdf.Shown(doc, index);
        IntPtr text = Native.FPDFText_LoadPage(page);
        try
        {
            int count = Native.FPDFText_CountChars(text);
            if (count <= 0) return "";
            var buffer = new byte[(count + 1) * 2];
            int written = Native.FPDFText_GetText(text, 0, count, buffer);
            return ThaiText.Fix(Encoding.Unicode.GetString(buffer, 0, Math.Max(0, written - 1) * 2));
        }
        finally
        {
            Native.FPDFText_ClosePage(text);
            Native.FPDF_ClosePage(page);
        }
    }

    // PNG of one page, long side about 'size' pixels, for an AI to read scanned pages.
    public static byte[] PageImage(IntPtr doc, int index, int size)
    {
        double pw, ph;
        Native.FPDF_GetPageSizeByIndex(doc, index, out pw, out ph);
        double scale = size / Math.Max(pw, ph);
        int w = Math.Max(1, (int)(pw * scale)), h = Math.Max(1, (int)(ph * scale));
        using (var bitmap = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            IntPtr target = Native.FPDFBitmap_CreateEx(w, h, 4, data.Scan0, data.Stride);
            Native.FPDFBitmap_FillRect(target, 0, 0, w, h, 0xFFFFFFFF);
            IntPtr page = Pdf.Shown(doc, index);
            Native.FPDF_RenderPageBitmap(target, page, 0, 0, w, h, 0, 1);
            Native.FPDF_ClosePage(page);
            Native.FPDFBitmap_Destroy(target);
            bitmap.UnlockBits(data);
            using (var memory = new MemoryStream())
            {
                bitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                return memory.ToArray();
            }
        }
    }

    // ---- edits in place: every one keeps a backup first, so it can be undone ----

    // Stable short folder name for a file path.
    public static string Key(string path)
    {
        using (var sha = System.Security.Cryptography.SHA1.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToLowerInvariant()));
            return BitConverter.ToString(hash).Replace("-", "");
        }
    }

    static string BackupDir(string path)
    {
        string dir = Path.Combine(DataDir, "backups", Key(path));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static void ForgetBackups(string path) { Directory.Delete(BackupDir(path), true); }

    // Writes a new file from pages of any number of sources. 'open' holds documents the caller already has.
    public static void Build(IList<PageItem> items, string output, IDictionary<string, IntPtr> open = null)
    {
        if (items.Count == 0) throw new ArgumentException(L.T("ไม่มีหน้าให้บันทึก", "There are no pages to save"));
        Init();
        RefuseExisting(output);
        var sources = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
        var mine = new List<IntPtr>();
        IntPtr dest = Native.FPDF_CreateNewDocument();
        try
        {
            for (int start = 0; start < items.Count; )
            {
                string name = items[start].Source;
                IntPtr src;
                if (!sources.TryGetValue(name, out src))
                {
                    if (open == null || !open.TryGetValue(name, out src)) mine.Add(src = Open(name, items[start].Password));
                    sources[name] = src;
                }
                int end = start;
                var numbers = new List<string>();
                while (end < items.Count && string.Equals(items[end].Source, name, StringComparison.OrdinalIgnoreCase))
                    numbers.Add((items[end++].Index + 1).ToString());
                int at = Native.FPDF_GetPageCount(dest);
                Import(dest, src, string.Join(",", numbers.ToArray()));
                for (int i = start; i < end; i++)
                {
                    if (items[i].Turns % 4 == 0) continue;
                    IntPtr page = Native.FPDF_LoadPage(dest, at + i - start);
                    Native.FPDFPage_SetRotation(page, (Native.FPDFPage_GetRotation(page) + items[i].Turns) % 4);
                    Native.FPDF_ClosePage(page);
                }
                start = end;
            }
            Save(dest, output);
        }
        finally
        {
            Close(dest);
            foreach (IntPtr src in mine) Close(src);
        }
    }

    // 'change' edits the open document, or returns a new document to save instead.
    static int Edit(string path, Func<IntPtr, IntPtr> change)
    {
        IntPtr doc = Open(path, null);
        IntPtr result = doc;
        try
        {
            result = change(doc);
            string backup = Path.Combine(BackupDir(path), DateTime.UtcNow.Ticks.ToString("D19") + ".pdf");
            File.Copy(path, backup);
            try { Save(result, path, true); }
            catch { File.Delete(backup); throw; }
            return Native.FPDF_GetPageCount(result);
        }
        finally
        {
            if (result != doc) Close(result);
            Close(doc);
        }
    }

    public static int Arrange(string path, string order)
    {
        return Edit(path, doc =>
        {
            var numbers = new List<string>();
            foreach (int p in ParseRange(order, Native.FPDF_GetPageCount(doc))) numbers.Add((p + 1).ToString());
            IntPtr dest = Native.FPDF_CreateNewDocument();
            try { Import(dest, doc, string.Join(",", numbers.ToArray())); }
            catch { Close(dest); throw; }
            return dest;
        });
    }

    public static int DeletePages(string path, string range)
    {
        return Edit(path, doc =>
        {
            int count = Native.FPDF_GetPageCount(doc);
            var pages = new SortedSet<int>(ParseRange(range, count));
            if (pages.Count == count) throw new ArgumentException(L.T("ลบทุกหน้าไม่ได้", "You cannot delete every page"));
            foreach (int p in pages.Reverse()) Native.FPDFPage_Delete(doc, p);
            return doc;
        });
    }

    public static int Rotate(string path, string range, int degrees)
    {
        if (degrees % 90 != 0) throw new ArgumentException(L.T("องศาต้องเป็น 90, 180 หรือ 270", "The angle must be 90, 180 or 270"));
        return Edit(path, doc =>
        {
            foreach (int p in new SortedSet<int>(ParseRange(range, Native.FPDF_GetPageCount(doc))))
            {
                IntPtr page = Native.FPDF_LoadPage(doc, p);
                int turns = (Native.FPDFPage_GetRotation(page) + degrees / 90) % 4;
                Native.FPDFPage_SetRotation(page, (turns + 4) % 4);
                Native.FPDF_ClosePage(page);
            }
            return doc;
        });
    }

    // Inserts pages of another file before page 'at' (1-based; page count + 1 appends).
    public static int Insert(string path, string from, string range, int at)
    {
        return Edit(path, doc =>
        {
            int count = Native.FPDF_GetPageCount(doc);
            if (at < 1 || at > count + 1) throw new ArgumentException(L.T("ตำแหน่งแทรกต้องอยู่ระหว่าง 1 ถึง ", "The insert position must be between 1 and ") + (count + 1));
            IntPtr src = Open(from, null);
            try
            {
                string pages = null;
                if (!string.IsNullOrEmpty(range))
                {
                    var numbers = new List<string>();
                    foreach (int p in ParseRange(range, Native.FPDF_GetPageCount(src))) numbers.Add((p + 1).ToString());
                    pages = string.Join(",", numbers.ToArray());
                }
                if (Native.FPDF_ImportPages(doc, src, pages, at - 1) == 0) throw new IOException(L.T("คัดลอกหน้าไม่สำเร็จ", "Could not copy the pages"));
            }
            finally { Close(src); }
            return doc;
        });
    }

    public static int Undo(string path)
    {
        if (Directory.GetFiles(BackupDir(path), "*.pdf").Length == 0) throw new InvalidOperationException(L.T("ไม่มีการแก้ไขให้ย้อนกลับ", "Nothing to undo"));
        var backups = Directory.GetFiles(BackupDir(path), "*.pdf");
        if (backups.Length == 0) throw new InvalidOperationException(L.T("ไม่มีการแก้ไขให้ย้อนกลับ", "Nothing to undo"));
        Array.Sort(backups, StringComparer.Ordinal);
        string last = backups[backups.Length - 1];
        string temp = path + ".undo.tmp";
        File.Copy(last, temp, true);
        File.Replace(temp, path, null);
        File.Delete(last);
        return PageCount(path);
    }

    public static List<string> SplitNames(string input, string folder, int pageCount)
    {
        var names = new List<string>();
        string stem = Path.GetFileNameWithoutExtension(input);
        int digits = Math.Max(3, pageCount.ToString().Length);
        for (int i = 1; i <= pageCount; i++)
            names.Add(Path.Combine(folder, stem + "_p" + i.ToString().PadLeft(digits, '0') + ".pdf"));
        return names;
    }

    public static int Split(string input, string folder, string password)
    {
        IntPtr src = Open(input, password);
        try
        {
            var names = SplitNames(input, folder, Native.FPDF_GetPageCount(src));
            foreach (string name in names) RefuseExisting(name);
            for (int i = 0; i < names.Count; i++)
            {
                IntPtr dest = Native.FPDF_CreateNewDocument();
                try
                {
                    Import(dest, src, (i + 1).ToString());
                    Save(dest, names[i]);
                }
                finally { Close(dest); }
            }
            return names.Count;
        }
        finally { Close(src); }
    }
}
