using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Grid of page thumbnails: click to select, drag to reorder.
public class ThumbGrid : Control
{
    public readonly List<PageItem> Items = new List<PageItem>();
    readonly HashSet<PageItem> selected = new HashSet<PageItem>();
    readonly Dictionary<string, IntPtr> sources = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();
    int scroll, anchor = -1, pressed = -1, dropAt = -1;
    Point pressedAt;
    public event EventHandler Changed;
    public bool Dirty; // the user has rearranged something
    public IDictionary<string, IntPtr> Sources { get { return sources; } }

    public ThumbGrid()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    public int SelectedCount { get { return selected.Count; } }
    int CellW { get { return Theme.S(150); } }
    int CellH { get { return Theme.S(208); } }
    int Columns { get { return Math.Max(1, ClientSize.Width / CellW); } }
    int Left0 { get { return (ClientSize.Width - Columns * CellW) / 2; } }
    int Total { get { return (Items.Count + Columns - 1) / Columns * CellH + Theme.S(16); } }

    public void Add(string file, string password)
    {
        IntPtr doc;
        if (!sources.TryGetValue(file, out doc)) sources[file] = doc = Pdf.Open(file, password);
        for (int i = 0, n = Native.FPDF_GetPageCount(doc); i < n; i++) Items.Add(new PageItem { Source = file, Password = password, Index = i });
        Refresh_();
    }

    public List<PageItem> Selected() { return Items.Where(selected.Contains).ToList(); }

    readonly Stack<List<PageItem>> history = new Stack<List<PageItem>>();

    // Remember the list before changing it.
    void Snapshot()
    {
        history.Push(Items.Select(p => new PageItem { Source = p.Source, Password = p.Password, Index = p.Index, Turns = p.Turns }).ToList());
    }

    public void Undo()
    {
        if (history.Count == 0) return;
        var back = history.Pop();
        Items.Clear();
        Items.AddRange(back);
        selected.Clear();
        anchor = -1;
        Dirty = true;
        Refresh_();
    }

    public void Rotate()
    {
        Snapshot();
        foreach (var item in selected.Count > 0 ? Selected() : Items) item.Turns = (item.Turns + 1) % 4;
        Dirty = true;
        Refresh_();
    }

    public void Delete()
    {
        if (selected.Count == 0) return;
        Snapshot();
        Items.RemoveAll(selected.Contains);
        selected.Clear();
        anchor = -1;
        Dirty = true;
        Refresh_();
    }

    public void SelectAll_()
    {
        foreach (var item in Items) selected.Add(item);
        Refresh_();
    }

    // Moves the selected pages, keeping their order, so they start before position 'to'.
    public void MoveSelected(int to)
    {
        var moving = Selected();
        if (moving.Count == 0) return;
        Snapshot();
        to = Math.Max(0, Math.Min(to, Items.Count));
        int before = Items.Take(to).Count(selected.Contains);
        Items.RemoveAll(selected.Contains);
        Items.InsertRange(to - before, moving);
        Dirty = true;
        Refresh_();
    }

    public void Select_(int index)
    {
        selected.Clear();
        selected.Add(Items[index]);
        anchor = index;
        Refresh_();
    }

    void Refresh_()
    {
        scroll = Math.Max(0, Math.Min(scroll, Total - ClientSize.Height));
        Invalidate();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    Rectangle Cell(int i)
    {
        return new Rectangle(Left0 + i % Columns * CellW, Theme.S(8) + i / Columns * CellH - scroll, CellW, CellH);
    }

    int IndexAt(Point p)
    {
        for (int i = 0; i < Items.Count; i++)
            if (Cell(i).Contains(p)) return i;
        return -1;
    }

    Bitmap Thumb(PageItem item)
    {
        string key = item.Source + "|" + item.Index + "|" + item.Turns;
        Bitmap bitmap;
        if (thumbs.TryGetValue(key, out bitmap)) return bitmap;
        if (thumbs.Count >= 160) ClearThumbs();
        IntPtr doc = sources[item.Source], page = Pdf.Shown(doc, item.Index);
        double pw, ph;
        Native.FPDF_GetPageSizeByIndex(doc, item.Index, out pw, out ph);
        if (item.Turns % 2 == 1) { double t = pw; pw = ph; ph = t; }
        double scale = Math.Min(Theme.S(126) / pw, Theme.S(164) / ph);
        int w = Math.Max(1, (int)(pw * scale)), h = Math.Max(1, (int)(ph * scale));
        bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        IntPtr target = Native.FPDFBitmap_CreateEx(w, h, 4, data.Scan0, data.Stride);
        Native.FPDFBitmap_FillRect(target, 0, 0, w, h, 0xFFFFFFFF);
        Native.FPDF_RenderPageBitmap(target, page, 0, 0, w, h, item.Turns, 1);
        Native.FPDFBitmap_Destroy(target);
        bitmap.UnlockBits(data);
        Native.FPDF_ClosePage(page);
        thumbs[key] = bitmap;
        return bitmap;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Canvas);
        if (Items.Count == 0) TextRenderer.DrawText(g, L.T("กด \"เพิ่มไฟล์\" เพื่อเริ่ม", "Press \"Add files\" to start"), Theme.Ui, ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        for (int i = 0; i < Items.Count; i++)
        {
            var cell = Cell(i);
            if (cell.Bottom < 0) continue;
            if (cell.Top > ClientSize.Height) break;
            var card = Rectangle.Inflate(cell, -Theme.S(6), -Theme.S(6));
            bool on = selected.Contains(Items[i]);
            using (var path = Theme.Round(card, Theme.S(10)))
            using (var brush = new SolidBrush(on ? Theme.Hover : Theme.Bar))
            using (var pen = new Pen(on ? Theme.Accent : Theme.Line, on ? Theme.S(2) : 1))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            var thumb = Thumb(Items[i]);
            g.DrawImageUnscaled(thumb, card.X + (card.Width - thumb.Width) / 2, card.Y + Theme.S(6) + (Theme.S(164) - thumb.Height) / 2);
            TextRenderer.DrawText(g, (i + 1) + "  ·  " + Path.GetFileNameWithoutExtension(Items[i].Source), Theme.Ui,
                new Rectangle(card.X + Theme.S(4), card.Bottom - Theme.S(24), card.Width - Theme.S(8), Theme.S(22)), on ? Theme.Text : Theme.Muted, flags);
        }
        if (dropAt >= 0)
        {
            var cell = dropAt < Items.Count ? Cell(dropAt) : Cell(Items.Count - 1);
            int x = dropAt < Items.Count ? cell.Left : cell.Right - Theme.S(3);
            using (var brush = new SolidBrush(Theme.Accent)) g.FillRectangle(brush, x, cell.Top + Theme.S(8), Theme.S(3), cell.Height - Theme.S(16));
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        int i = IndexAt(e.Location);
        pressed = i;
        pressedAt = e.Location;
        if (i < 0) { selected.Clear(); Refresh_(); return; }
        if ((ModifierKeys & Keys.Control) != 0)
        {
            if (!selected.Remove(Items[i])) selected.Add(Items[i]);
            anchor = i;
        }
        else if ((ModifierKeys & Keys.Shift) != 0 && anchor >= 0 && anchor < Items.Count)
        {
            selected.Clear();
            for (int k = Math.Min(i, anchor); k <= Math.Max(i, anchor); k++) selected.Add(Items[k]);
        }
        else if (!selected.Contains(Items[i])) { selected.Clear(); selected.Add(Items[i]); anchor = i; }
        Refresh_();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || pressed < 0) return;
        if (Math.Abs(e.X - pressedAt.X) + Math.Abs(e.Y - pressedAt.Y) < Theme.S(8) && dropAt < 0) return;
        if (e.Y < Theme.S(30)) scroll -= Theme.S(24);
        if (e.Y > ClientSize.Height - Theme.S(30)) scroll += Theme.S(24);
        scroll = Math.Max(0, Math.Min(scroll, Total - ClientSize.Height));
        int column = Math.Max(0, Math.Min(Columns, (e.X - Left0 + CellW / 2) / CellW));
        int row = Math.Max(0, (e.Y + scroll - Theme.S(8)) / CellH);
        dropAt = Math.Min(Items.Count, row * Columns + column);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int to = dropAt;
        dropAt = pressed = -1;
        if (to >= 0) MoveSelected(to);
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll -= e.Delta * Theme.S(90) / 120;
        Refresh_();
    }

    void ClearThumbs()
    {
        foreach (var bitmap in thumbs.Values) bitmap.Dispose();
        thumbs.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ClearThumbs();
            foreach (IntPtr doc in sources.Values) Pdf.Close(doc);
            sources.Clear();
        }
        base.Dispose(disposing);
    }
}

// Merge, reorder, rotate and delete pages. Nothing is written until the user saves a new file.
public class OrganizerForm : DarkForm
{
    public readonly ThumbGrid Grid = new ThumbGrid { Dock = DockStyle.Fill };
    public string Output;
    readonly FlatButton save, saveSelected, delete;
    readonly string suggested;

    public OrganizerForm(string suggestedName) : base(L.T("จัดหน้า / รวมไฟล์", "Organise / merge"), 960, 680)
    {
        suggested = suggestedName;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimumSize = new Size(Theme.S(620), Theme.S(420));

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Theme.S(70), Padding = new Padding(Theme.S(8), Theme.S(6), 0, 0), BackColor = Theme.Bar };
        Func<string, string, Color, Action, FlatButton> tool = (glyph, text, color, action) =>
        {
            var button = new FlatButton(glyph, text).AsTile(92, 58);
            button.IconColor = color;
            button.Click += (s, e) => Guard(action);
            top.Controls.Add(button);
            return button;
        };
        tool("\uE710", L.T("เพิ่มไฟล์", "Add files"), Theme.Text, AddFiles);
        tool("\uE7A7", L.T("ย้อนกลับ", "Undo"), Theme.Text, Grid.Undo);
        tool("\uE7AD", L.T("หมุน", "Rotate"), Theme.Text, Grid.Rotate);
        delete = tool("\uE74D", L.T("ลบหน้า", "Delete"), Theme.Danger, Grid.Delete);
        saveSelected = tool("\uE74E", L.T("บันทึกที่เลือก", "Save selected"), Theme.Text, () => Save(Grid.Selected(), false));
        top.Controls.Add(new Label { Text = L.T("ลากเพื่อสลับหน้า · Ctrl/Shift เลือกหลายหน้า", "Drag to reorder · Ctrl/Shift selects several"), AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(Theme.S(14), Theme.S(20), 0, 0) });

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Theme.S(54), FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, Theme.S(10), Theme.S(10), 0), BackColor = Theme.Bar };
        save = new FlatButton("\uE73E", L.T("ตกลง บันทึกเป็นไฟล์ใหม่", "Save as new file"), true);
        save.Click += (s, e) => Guard(() => Save(Grid.Items, true));
        var cancel = new FlatButton("\uE711", L.T("ยกเลิก", "Cancel"));
        cancel.Click += (s, e) => Close();
        bottom.Controls.Add(save);
        bottom.Controls.Add(cancel);

        Controls.Add(Grid);
        Controls.Add(top);
        Controls.Add(bottom);
        Grid.Changed += (s, e) => Update_();
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Delete) Grid.Delete();
            if (e.Control && e.KeyCode == Keys.A) Grid.SelectAll_();
            if (e.Control && e.KeyCode == Keys.Z) Grid.Undo();
        };
        Update_();
    }

    void Update_()
    {
        save.Enabled = Grid.Items.Count > 0;
        delete.Enabled = saveSelected.Enabled = Grid.SelectedCount > 0;
    }

    void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    public void AddFiles()
    {
        using (var dialog = new OpenFileDialog { Filter = "PDF|*.pdf", Multiselect = true, Title = L.T("เลือกไฟล์ที่จะเพิ่ม (เลือกหลายไฟล์ได้)", "Choose files to add (several allowed)") })
            if (dialog.ShowDialog(this) == DialogResult.OK)
                foreach (string file in dialog.FileNames) Guard(() => AddOne(Path.GetFullPath(file)));
    }

    void AddOne(string file)
    {
        if (SafeView.Unchecked(file))
        {
            if (MessageBox.Show(this, Path.GetFileName(file) + "\n\n" + L.T("ไฟล์นี้มาจากอินเทอร์เน็ต การจัดหน้าไม่มีโหมดปลอดภัย เพิ่มเฉพาะเมื่อรู้จักคนส่ง เพิ่มไหม", "This file came from the internet and arranging pages has no safe view. Add it only if you know the sender. Add it?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            SafeView.Remember(file, false);
        }
        string password = null;
        while (true)
        {
            try { Grid.Add(file, password); break; }
            catch (PasswordRequiredException)
            {
                password = Prompt.Ask(this, L.T("รหัสผ่าน", "Password"), L.T("รหัสผ่านของ ", "Password for ") + Path.GetFileName(file), true);
                if (password == null) return;
            }
        }
        Grid.Dirty = true;
    }

    public bool ConfirmDiscard = true;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult != DialogResult.OK && ConfirmDiscard && Grid.Dirty && e.CloseReason == CloseReason.UserClosing
            && MessageBox.Show(this, L.T("ทิ้งการจัดหน้าที่ยังไม่บันทึกใช่ไหม", "Discard the unsaved arrangement?"), Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
            e.Cancel = true;
        base.OnFormClosing(e);
    }

    // Asks for a new name; Pdf.Build refuses any file that already exists.
    void Save(List<PageItem> items, bool close)
    {
        if (items.Any(i => i.Password != null) && MessageBox.Show(this, L.T("ไฟล์ต้นทางมีรหัสผ่าน แต่ไฟล์ใหม่จะไม่มีรหัสผ่าน บันทึกต่อไหม", "A source file has a password, but the new file will not have one. Save anyway?"), Text, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        string folder = Path.GetDirectoryName(Forbidden ?? (items.Count > 0 ? items[0].Source : ""));
        using (var dialog = new SaveFileDialog { Filter = "PDF|*.pdf", InitialDirectory = folder, FileName = Path.GetFileName(Pdf.FreeName(folder, suggested)), OverwritePrompt = false, Title = L.T("บันทึกเป็นไฟล์ใหม่", "Save as new file") })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            UseWaitCursor = true;
            try { Pdf.Build(items, dialog.FileName, Grid.Sources); }
            finally { UseWaitCursor = false; }
            if (close)
            {
                Output = dialog.FileName;
                DialogResult = DialogResult.OK;
            }
            else MessageBox.Show(this, L.T("บันทึกแล้ว: ", "Saved: ") + Path.GetFileName(dialog.FileName), Text);
        }
    }

    public string Forbidden; // the file open in the viewer; its folder is where saving starts
}
