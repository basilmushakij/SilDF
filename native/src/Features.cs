using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

// The "tools" and "AI" menus of the main window.
public partial class MainForm
{
    void ShowTools()
    {
        ToolsMenu().Show(toolsButton, 0, toolsButton.Height);
    }

    void ShowAi()
    {
        AiMenu().Show(aiButton, 0, aiButton.Height);
    }

    // A small grey title over each group of commands.
    static void Group(ContextMenuStrip menu, string title)
    {
        if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripLabel(title) { ForeColor = Theme.Muted });
    }

    static ToolStripMenuItem Item(ContextMenuStrip menu, string text, string keys, bool enabled, Action action)
    {
        var item = new ToolStripMenuItem(text, null, (s, e) => action()) { ShortcutKeyDisplayString = keys, Enabled = enabled };
        menu.Items.Add(item);
        return item;
    }

    public ContextMenuStrip ToolsMenu()
    {
        var menu = Theme.Menu();
        bool open = doc != IntPtr.Zero;
        Group(menu, L.T("ไฟล์นี้", "This file"));
        Item(menu, L.T("พิมพ์", "Print"), "Ctrl+P", open, () => Guard(Print));
        Item(menu, L.T("บีบไฟล์ให้ไม่เกินขนาด", "Compress to a size limit"), null, open, () => Guard(Shrink));
        Group(menu, L.T("แยกหน้า", "Split"));
        Item(menu, L.T("แยกตามช่วงหน้า", "By page range"), null, open, () => Guard(SplitRange));
        Item(menu, L.T("แยกเป็นไฟล์ละ 1 หน้า", "One file per page"), null, open, () => Guard(Split));
        Group(menu, L.T("มุมมอง", "View"));
        Item(menu, L.T("เต็มจอ", "Full screen"), "F11", open, ToggleFullScreen);
        Item(menu, View.Night ? L.T("ปิดโหมดถนอมสายตา", "Turn night mode off") : L.T("โหมดถนอมสายตา", "Night mode"), "Ctrl+I", true, ToggleNight);
        Group(menu, L.T("ประวัติ", "History"));
        Item(menu, L.T("เปิดแท็บที่เพิ่งปิด", "Reopen closed tab"), "Ctrl+Shift+T", closed.Count > 0, () => Guard(ReopenClosed));
        Item(menu, L.T("ล้างประวัติและสำเนาที่ค้าง", "Clear history and drafts"), null, true, () => Guard(ClearHistory));
        return menu;
    }

    public ContextMenuStrip AiMenu()
    {
        var menu = Theme.Menu();
        Group(menu, L.T("อ่านและตรวจ", "Read and check"));
        AiItem(menu, 0);
        AiItem(menu, 2);
        Group(menu, L.T("แปลงเป็นไฟล์", "Convert"));
        AiItem(menu, 1);
        AiItem(menu, AiTasks.Table);
        return menu;
    }

    void AiItem(ContextMenuStrip menu, int task)
    {
        Item(menu, AiTasks.Names[task], null, doc != IntPtr.Zero, () => Guard(() =>
        {
            CurrentSource();
            using (var form = new AiForm(task, path)) form.ShowDialog(this);
        }));
    }

    // Long jobs and dialogs get their own handle, so a reload of the tab cannot pull it away.
    void WithOwnCopy(Action<IntPtr, string> work)
    {
        string original = path;
        // a private copy: another program cutting the real file short cannot crash a long job
        string copy = Housekeeping.Copy(CurrentSource());
        try
        {
            IntPtr own = Pdf.Open(copy, password);
            try { work(own, original); }
            finally { Pdf.Close(own); }
        }
        finally { Housekeeping.Remove(copy); }
    }

    void Print()
    {
        if (SafeView.Active) return;
        int page = View.CurrentPage;
        WithOwnCopy((own, original) => Printing.Ask(this, own, Path.GetFileName(original), page));
    }

    string AskNewPdf(string folder, string name)
    {
        using (var dialog = new SaveFileDialog { Filter = "PDF|*.pdf", InitialDirectory = folder, OverwritePrompt = false, FileName = Path.GetFileName(Pdf.FreeName(folder, name)) })
            return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    bool KeepsNoPassword(string what)
    {
        return password == null || MessageBox.Show(this, L.T("ไฟล์นี้มีรหัสผ่าน แต่ไฟล์", "This file has a password, but the ") + what + L.T("ใหม่จะไม่มีรหัสผ่าน ทำต่อไหม", " file will not have one. Continue?"), Brand.Name, MessageBoxButtons.OKCancel) == DialogResult.OK;
    }

    void Shrink()
    {
        if (!KeepsNoPassword(L.T("ที่บีบแล้ว", "compressed"))) return;
        string saved = null;
        string result = null;
        WithOwnCopy((own, original) =>
        {
            double now = new FileInfo(Draft.Current(original)).Length / 1048576.0;
            string answer = Prompt.Ask(this, L.T("บีบไฟล์", "Compress"), L.T("ตอนนี้ ", "It is ") + now.ToString("0.0") + L.T(" MB ต้องการไม่เกินกี่ MB (หน้าจะกลายเป็นภาพ)", " MB now. Largest size in MB? (pages become pictures)"), false);
            if (answer == null) return;
            double limit;
            if (!double.TryParse(answer.Trim(), out limit) || limit <= 0) { View.ShowToast(L.T("ใส่ตัวเลขเป็น MB เช่น 2", "Type a number of MB, such as 2")); return; }
            if (now <= limit) { View.ShowToast(L.T("ไฟล์เล็กกว่านั้นอยู่แล้ว", "The file is already smaller than that")); return; }
            string output = AskNewPdf(Path.GetDirectoryName(original), Path.GetFileNameWithoutExtension(original) + L.T("-เล็ก.pdf", "-small.pdf"));
            if (output == null) return;
            long size = 0;
            if (!Progress.Run(this, L.T("กำลังบีบไฟล์", "Compressing"), report => size = ImagePdf.Shrink(own, output, (long)(limit * 1048576), report))) return;
            if (size > 0) { saved = output; result = now.ToString("0.0") + " MB → " + (size / 1048576.0).ToString("0.0") + " MB"; }
            else View.ShowToast(L.T("บีบให้ถึงขนาดนั้นไม่ได้ ลองตั้งให้ใหญ่ขึ้นหรือแบ่งไฟล์", "It cannot get that small. Allow a larger size or split the file"));
        });
        if (saved == null) return;
        OpenFile(saved);
        View.ShowToast(result);
    }

    void SplitRange()
    {
        using (var ask = new SplitRangeForm(View.PageCount))
        {
            if (ask.ShowDialog(this) != DialogResult.OK) return;
            if (!KeepsNoPassword(L.T("ที่แยก", "split"))) return;
            string original = path;
            string output = AskNewPdf(Path.GetDirectoryName(original), Path.GetFileNameWithoutExtension(original) + L.T(" หน้า ", " pages ") + ask.Range + ".pdf");
            if (output == null) return;
            string other = RangeSplit.Save(Draft.Current(original), ask.Range, output, ask.AlsoRest, password);
            OpenFile(output);
            if (other != null) OpenFile(other);
            View.ShowToast(other == null ? L.T("บันทึกแล้ว", "Saved") : L.T("บันทึกแล้ว 2 ไฟล์", "Saved 2 files"));
        }
    }

    void ClearHistory()
    {
        if (tabs.Exists(t => Draft.Exists(t.Path))) { MessageBox.Show(this, L.T("มีแท็บที่ยังไม่ได้บันทึกหรือทิ้งการแก้ไข จัดการให้เสร็จก่อน", "A tab has unsaved changes. Save or discard them first"), L.T("ล้างประวัติ", "Clear history")); return; }
        if (MessageBox.Show(this, L.T("ลบรายการไฟล์ล่าสุด สำเนาที่แก้ค้างไว้ (รวมที่ยังไม่ได้บันทึก) และข้อมูลสำหรับย้อนกลับ\nไฟล์ PDF ของคุณไม่ถูกลบ ลบแล้วกู้คืนไม่ได้", "Deletes the recent list, drafts (including unsaved ones) and undo data.\nYour PDF files are not deleted. This cannot be undone"), L.T("ล้างประวัติ", "Clear history"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        Housekeeping.Clear();
        View.ShowToast(L.T("ล้างแล้ว", "Cleared"));
    }

    void PhotosToPdf()
    {
        if (SafeView.Active) return;
        var files = new List<string>();
        using (var dialog = new OpenFileDialog { Filter = L.T("รูปภาพ|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff", "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff"), Multiselect = true, Title = L.T("เลือกรูป (เรียงหน้าตามชื่อไฟล์)", "Choose pictures (pages follow file names)") })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            files.AddRange(dialog.FileNames);
        }
        files.Sort(Pdf.ByName);
        string output = AskNewPdf(Path.GetDirectoryName(files[0]), Path.GetFileNameWithoutExtension(files[0]) + ".pdf");
        if (output == null) return;
        UseWaitCursor = true;
        try { ImagePdf.FromPhotos(files, output); }
        catch (ArgumentException) { throw new IOException(L.T("มีรูปที่เปิดไม่ได้ในชุดที่เลือก", "One of the chosen pictures cannot be opened")); }
        finally { UseWaitCursor = false; }
        OpenFile(output);
    }
}
