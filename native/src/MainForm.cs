using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public partial class MainForm : Form
{
    public readonly PageView View = new PageView { Dock = DockStyle.Fill };
    IntPtr doc;
    string path, password;

    Field pageField, findField;
    Label total;
    FlatButton zoomButton;
    Control[] findControls;
    Panel top, pill, draftBar;
    NotifyIcon tray;
    bool resident, quitting;
    FlowLayoutPanel welcome;
    readonly ToolTip tips = new ToolTip();
    readonly List<Tab> tabs = new List<Tab>();
    int active = -1;
    TabStrip strip;
    public Sidebar Pages;

    static string SidebarSetting { get { return Path.Combine(Pdf.DataDir, "sidebar.txt"); } }
    bool wantSidebar = true;

    public void ToggleSidebar()
    {
        wantSidebar = !wantSidebar;
        try { File.WriteAllText(SidebarSetting, wantSidebar ? "on" : "off"); }
        catch (IOException) { } // only a preference
        catch (UnauthorizedAccessException) { }
        Pages.Visible = wantSidebar && doc != IntPtr.Zero;
        Pages.Sync();
    }
    readonly Timer watcher = new Timer { Interval = 400 };
    string shownStamp, pendingStamp, reported;

    public MainForm()
    {
        Text = Brand.Name;
        Font = Theme.Ui;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Text;
        AutoScaleMode = AutoScaleMode.None;
        var screen = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(Theme.S(1000), screen.Width), Math.Min(Theme.S(760), screen.Height));
        MinimumSize = new Size(Math.Min(Theme.S(700), screen.Width), Theme.S(420));
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        AllowDrop = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (ArgumentException) { }

        BuildTopBar();
        BuildPill();
        BuildWelcome();
        BuildDraftBar();
        try { View.Night = File.Exists(NightFile) && File.ReadAllText(NightFile) == "on"; }
        catch (IOException) { }
        strip = new TabStrip { Dock = DockStyle.Fill, Visible = false, Tabs = tabs };
        strip.Selected += i => Guard(() => Activate(i));
        strip.CloseRequested += i => Guard(() => CloseTab(i));
        try { wantSidebar = !File.Exists(SidebarSetting) || File.ReadAllText(SidebarSetting) != "off"; }
        catch (IOException) { }
        Pages = new Sidebar(View) { Dock = DockStyle.Left, Visible = false };
        BuildCard();
        BuildNav();
        BuildTitleBar();
        Controls.Add(body);
        Controls.Add(nav);
        Controls.Add(titleBar);
        ShowSearch(false);
        search.Visible = false;

        View.ViewChanged += (s, e) => ShowPosition();
        watcher.Tick += (s, e) => { Receive(null); CheckForChange(); ShowLinks(); };
        watcher.Start();
        View.SizeChanged += (s, e) => PlaceOverlays();
        DragEnter += (s, e) => { if (DroppedPdfs(e.Data).Count > 0) e.Effect = DragDropEffects.Copy; };
        DragDrop += (s, e) =>
        {
            var files = DroppedPdfs(e.Data);
            // open after the drop returns so Explorer is not blocked by a password prompt
            foreach (string file in files)
            {
                string one = file;
                BeginInvoke((Action)(() => Guard(() => OpenFile(one))));
            }
        };
    }

    // ---- layout ----

    // Top bar: one row, one colour. Hidden until a file is open.
    void BuildTopBar()
    {
        var left = Bar(DockStyle.Left);
        left.Controls.Add(Button("\uE8FD", "", L.T("แถบหน้าด้านข้าง (F4)", "Page sidebar (F4)"), ToggleSidebar));
        left.Controls.Add(new Panel { Size = new Size(1, Theme.S(22)), BackColor = Theme.Line, Margin = new Padding(Theme.S(8), Theme.S(6), Theme.S(8), 0) });
        left.Controls.Add(Button("\uE8A9", L.T("จัดหน้า", "Organise"), L.T("สลับ หมุน ลบหน้า", "Reorder, rotate and delete pages"), Organize));
        toolsButton = Button("\uE90F", L.T("เครื่องมือ", "Tools"), L.T("พิมพ์ บีบไฟล์ แยกหน้า มุมมอง", "Print, compress, split, view"), ShowTools);
        aiButton = Button("\uE99A", "AI", L.T("สรุป ตรวจ และแปลงเป็น Word หรือ Excel", "Summarise, check, convert to Word or Excel"), ShowAi);
        left.Controls.Add(toolsButton);
        left.Controls.Add(aiButton);

        // search lives in the title bar
        findField = new Field(Theme.S(380), L.T("ค้นหาในไฟล์ (Ctrl+F)", "Search in file (Ctrl+F)"));
        var matches = new Label { AutoSize = false, Size = new Size(Theme.S(64), Theme.S(34)), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted, Margin = new Padding(0) };
        var previous = Button("\uE70E", "", L.T("ก่อนหน้า (Shift+Enter)", "Previous (Shift+Enter)"), FindPrevious);
        var next = Button("\uE70D", "", L.T("ถัดไป (Enter)", "Next (Enter)"), FindNext);
        View.SearchChanged += () => matches.Text = View.MatchNumber == 0 ? "" : View.MatchNumber + " / " + View.MatchCount + (View.CountComplete ? "" : "+");
        var close = Button("\uE711", "", L.T("ปิดการค้นหา (Esc)", "Close search (Esc)"), () => ShowSearch(false));
        findControls = new Control[] { matches, previous, next, close };
        search = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Theme.Bar, Margin = new Padding(0) };
        search.Controls.AddRange(new Control[] { findField, matches, previous, next, close });

        top = new Panel { Dock = DockStyle.Top, Height = Theme.S(53), BackColor = Theme.Canvas, Visible = false };
        top.Controls.Add(left);
        Action fitBar = () =>
        {
            var buttons = left.Controls.OfType<FlatButton>().ToList();
            foreach (var b in buttons) b.Compact = false;
            if (left.PreferredSize.Width > top.Width) foreach (var b in buttons) b.Compact = true;
        };
        top.SizeChanged += (s, e) => fitBar();
        top.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Line });

        findField.Box.Enter += (s, e) => { if (!searching) ShowSearch(true); };
        findField.Box.TextChanged += (s, e) => View.ResetSearch();
        findField.Box.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            if (e.Shift) FindPrevious(); else FindNext();
        };
    }

    FlatButton connectButton, toolsButton, aiButton, welcomeConnect;
    bool searching;
    int ticks;

    // Green mark on the button while an AI is connected.
    void ShowLinks()
    {
        if (!Visible || ticks++ % 5 != 0) return;
        bool live = Connect.Live().Count > 0;
        if (live == connectButton.Dot) return;
        connectButton.Dot = live;
        connectButton.Invalidate();
        if (welcomeConnect != null && !welcomeConnect.IsDisposed) { welcomeConnect.Dot = live; welcomeConnect.Invalidate(); }
        tips.SetToolTip(connectButton, live ? L.T("AI กำลังเชื่อมต่ออยู่", "An AI is connected") : L.T("เชื่อมกับ AI และเมนูคลิกขวา", "Connect AI and the right-click menu"));
    }

    // Shown while there are unsaved changes (for example made by an AI through MCP).
    void BuildDraftBar()
    {
        draftBar = new Panel { Dock = DockStyle.Top, Height = Theme.S(46), BackColor = Theme.DraftBack, Visible = false };
        var label = new Label { Text = L.T("กำลังดูฉบับแก้ไขที่ยังไม่บันทึก  ·  ไฟล์เดิมไม่ถูกแตะ", "Unsaved draft  ·  the original is untouched"), AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Theme.S(12), 0, 0, 0), ForeColor = Theme.Draft, AutoEllipsis = true };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, Theme.S(6), Theme.S(8), 0) };
        buttons.Controls.Add(Button("\uE711", L.T("ทิ้งการแก้ไข", "Discard"), L.T("กลับไปใช้ไฟล์เดิม", "Go back to the original"), DiscardDraft));
        buttons.Controls.Add(Button("\uE73E", L.T("ตกลง บันทึกเป็นไฟล์ใหม่", "Save as new file"), L.T("ไฟล์เดิมยังอยู่", "The original stays"), SaveDraft, true));
        draftBar.Controls.Add(label);
        draftBar.Controls.Add(buttons);
    }

    void SaveDraft()
    {
        string output = AskSave(Path.GetFileNameWithoutExtension(path) + L.T(" (แก้ไข).pdf", " (edited).pdf"));
        if (output == null) return;
        if (Stamp(CurrentSource()) != shownStamp)
        {
            CheckForChange();
            View.ShowToast(L.T("ฉบับแก้ไขเพิ่งเปลี่ยน ตรวจดูก่อนแล้วกดบันทึกอีกครั้ง", "The draft just changed. Check it, then save again"));
            return;
        }
        Draft.Commit(path, output);
        OpenFile(output);
        View.ShowToast(L.T("บันทึกแล้ว: ", "Saved: ") + Path.GetFileName(output));
    }

    void DiscardDraft()
    {
        if (MessageBox.Show(this, L.T("ทิ้งการแก้ไขทั้งหมดใช่ไหม", "Discard all changes?"), Brand.Name, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Draft.Discard(path);
        CheckForChange();
    }

    // Floating bar over the page: page number and zoom.
    void BuildPill()
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Bar, Location = new Point(Theme.S(8), Theme.S(5)), Margin = new Padding(0) };
        pageField = new Field(Theme.S(52), "");
        pageField.Box.TextAlign = HorizontalAlignment.Center;
        total = new Label { AutoSize = false, Size = new Size(Theme.S(48), Theme.S(34)), ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0) };
        var line = new Panel { Size = new Size(1, Theme.S(20)), BackColor = Theme.Line, Margin = new Padding(Theme.S(6), Theme.S(7), Theme.S(6), 0) };
        var minus = Button("\uE949", "", L.T("ซูมออก (Ctrl −)", "Zoom out (Ctrl −)"), () => View.SetZoom(View.Zoom / 1.2f));
        zoomButton = Button("", "100%", L.T("กลับไป 100%", "Back to 100%"), () => View.SetZoom(1f));
        zoomButton.Width = Theme.S(58);
        var plus = Button("\uE948", "", L.T("ซูมเข้า (Ctrl +)", "Zoom in (Ctrl +)"), () => View.SetZoom(View.Zoom * 1.2f));
        var fit = Button("\uE9A6", "", L.T("พอดีความกว้าง", "Fit width"), () => View.FitWidth());
        row.Controls.AddRange(new Control[] { pageField, total, line, minus, zoomButton, plus, fit });
        pill = new Panel { BackColor = Theme.Bar, Visible = false };
        pill.Controls.Add(row);
        var wanted = row.GetPreferredSize(Size.Empty);
        pill.Size = new Size(wanted.Width + Theme.S(16), Theme.S(44));
        using (var path = Theme.Round(new Rectangle(Point.Empty, pill.Size), Theme.S(21)))
            pill.Region = new Region(path);
        View.Controls.Add(pill);

        pageField.Box.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            int number;
            View.Focus();
            if (int.TryParse(pageField.Box.Text, out number)) View.GoToPage(number - 1);
            ShowPosition();
        };
    }

    static string RecentList { get { return Path.Combine(Pdf.DataDir, "recent.txt"); } }

    static List<string> Recent()
    {
        try
        {
            return File.Exists(RecentList) ? File.ReadAllLines(RecentList).Where(File.Exists).Take(5).ToList() : new List<string>();
        }
        catch (IOException) { return new List<string>(); }
    }

    static void Remember(string file)
    {
        var files = Recent();
        files.RemoveAll(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
        files.Insert(0, file);
        try { File.WriteAllLines(RecentList, files.Take(5).ToArray()); }
        catch (IOException) { } // the list is a convenience only
        catch (UnauthorizedAccessException) { }
    }

    // What can be done before a file is open.
    void BuildWelcome()
    {
        welcome = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Canvas };
        View.Controls.Add(welcome);
        FillWelcome();
    }

    void FillWelcome()
    {
        while (welcome.Controls.Count > 0) welcome.Controls[0].Dispose();
        int width = Theme.S(460);
        welcome.Controls.Add(new BrandHeader(width));
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        var open = Button("\uE8E5", L.T("เปิดไฟล์", "Open file"), "Ctrl+O", AskOpen, true);
        var merge = Button("\uE8C8", L.T("รวมไฟล์", "Merge files"), L.T("เอาหลายไฟล์มาต่อกันเป็นไฟล์ใหม่", "Join several files into a new one"), MergeFiles);
        var photos = Button("\uE91B", L.T("รูปเป็น PDF", "Images to PDF"), L.T("ทำรูปถ่ายหลายรูปเป็นไฟล์เดียว", "Turn several pictures into one file"), PhotosToPdf);
        var connect = Button("\uE71B", L.T("เชื่อมต่อ", "Connect"), L.T("เชื่อมกับ AI และเมนูคลิกขวา", "Connect AI and the right-click menu"), ShowConnect);
        foreach (var tile in new[] { open, merge, photos, connect })
        {
            tile.AsTile(109, 82);
            tile.Fill = Theme.Bar;
            tile.IconColor = Theme.Leaf;
            tile.Margin = new Padding(0, 0, tile == connect ? 0 : Theme.S(8), 0);
            actions.Controls.Add(tile);
        }
        welcomeConnect = connect;
        connect.Dot = connectButton != null && connectButton.Dot; // built later the first time
        welcome.Controls.Add(actions);
        welcome.Controls.Add(new Label { Text = L.T("หรือลากไฟล์ PDF มาวางที่นี่", "or drop a PDF here"), AutoSize = false, Size = new Size(width, Theme.S(30)), ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, Theme.S(6), 0, 0) });

        var recent = Recent();
        if (recent.Count == 0) return;
        welcome.Controls.Add(new Label { Text = L.T("เปิดล่าสุด", "Recent"), AutoSize = false, Size = new Size(width, Theme.S(28)), ForeColor = Theme.Text, TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, Theme.S(20), 0, Theme.S(4)) });
        foreach (string file in recent)
        {
            string target = file;
            var item = new RecentItem(target, width);
            item.Click += (s, e) => Guard(() => OpenFile(target));
            welcome.Controls.Add(item);
        }
    }

    void PlaceOverlays()
    {
        var area = View.ClientSize;
        pill.Location = new Point((area.Width - pill.Width) / 2, area.Height - pill.Height - Theme.S(16));
        var size = welcome.PreferredSize;
        var header = welcome.Controls.OfType<BrandHeader>().FirstOrDefault();
        if (header != null)
        {
            // a short window gives the room to the buttons and recent files
            bool fits = size.Height + (header.Visible ? 0 : header.Height + header.Margin.Vertical) + Theme.S(32) <= area.Height;
            if (header.Visible != fits)
            {
                header.Visible = fits;
                size = welcome.PreferredSize;
            }
        }
        welcome.Location = new Point((area.Width - size.Width) / 2, Math.Max(Theme.S(16), (area.Height - size.Height) * 2 / 5));
    }

    void ShowConnect()
    {
        if (SafeView.Active) return;
        using (var form = new ConnectForm()) form.ShowDialog(this);
    }

    void ShowSearch(bool on)
    {
        if (on && full) ToggleFullScreen();
        searching = on;
        foreach (var c in findControls) c.Visible = on;
        PlaceSearch();
        if (on)
        {
            findField.Box.Focus();
            findField.Box.SelectAll();
        }
        else
        {
            findField.Box.Text = "";
            View.Focus();
        }
    }

    static FlowLayoutPanel Bar(DockStyle dock)
    {
        return new FlowLayoutPanel { Dock = dock, AutoSize = true, WrapContents = false, Padding = new Padding(Theme.S(8), Theme.S(9), Theme.S(8), 0), BackColor = Theme.Canvas };
    }

    FlatButton Button(string glyph, string text, string tip, Action action, bool primary = false)
    {
        var button = new FlatButton(glyph, text, primary);
        button.Click += (s, e) => Guard(action);
        tips.SetToolTip(button, tip);
        return button;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        PlaceOverlays();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(Handle);
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x27); // ask for the frame again, without the caption
    }

    static List<string> DroppedPdfs(IDataObject data)
    {
        var files = data.GetData(DataFormats.FileDrop) as string[];
        var found = new List<string>();
        foreach (string file in files ?? new string[0])
            if (file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) found.Add(file);
        return found;
    }

    // Shows expected failures as a message instead of crashing.
    void Guard(Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            UseWaitCursor = false;
            MessageBox.Show(this, e.Message, Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ---- document ----

    void AskOpen()
    {
        if (SafeView.Active) return;
        using (var dialog = new OpenFileDialog { Filter = "PDF|*.pdf" })
            if (dialog.ShowDialog(this) == DialogResult.OK) OpenFile(dialog.FileName);
    }

    public void OpenFile(string file)
    {
        string secret = null;
        IntPtr next;
        string original = Path.GetFullPath(file), shown = Draft.Current(original);
        int open = tabs.FindIndex(t => string.Equals(t.Path, original, StringComparison.OrdinalIgnoreCase));
        if (open >= 0)
        {
            Activate(open);
            return;
        }
        string stamp = Stamp(shown);
        if (!SafeView.Active && OpenedSafely(original)) return;
        while (true)
        {
            try { next = Pdf.Open(shown, secret); break; }
            catch (IOException)
            {
                if (shown == original) throw;
                Draft.SetAside(original);
                shown = original;
                stamp = Stamp(shown);
            }
            catch (PasswordRequiredException)
            {
                secret = Prompt.Ask(this, L.T("รหัสผ่าน", "Password"), L.T("รหัสผ่านของ ", "Password for ") + Path.GetFileName(file), true);
                if (secret == null) return;
            }
        }
        Keep();
        var tab = new Tab { Path = original, Password = secret, Doc = next, Stamp = stamp, Draft = shown != original };
        tabs.Add(tab);
        Remember(original);
        Present(tabs.Count - 1, false);
        View.FitWidth(1.5f);
        int place = PlaceOf(original);
        if (place > 0 && place < View.PageCount)
        {
            View.GoToPage(place);
            View.ShowToast(L.T("อ่านต่อจากหน้า ", "Resumed at page ") + (place + 1) + L.T(" · กด Home เพื่อไปหน้าแรก", " · press Home for the first page"));
        }
    }

    // True when the file was handed to the restricted window (or the person cancelled).
    bool OpenedSafely(string file)
    {
        if (!File.Exists(file) || !SafeView.FromInternet(file)) return false;
        bool? safe = SafeView.Remembered(file);
        if (safe == null)
        {
            var answer = MessageBox.Show(this, Path.GetFileName(file) + "\n\n"
                + L.T("ไฟล์นี้มาจากอินเทอร์เน็ต เปิดแบบปลอดภัยไหม\n\nใช่ = อ่านได้อย่างเดียว ไฟล์อันตรายจะแก้ไฟล์ในเครื่องไม่ได้ (แนะนำถ้าไม่รู้จักคนส่ง)\nไม่ = เปิดตามปกติ ใช้ได้ทุกเครื่องมือ\n\nจะถามครั้งเดียวต่อไฟล์",
                    "This file came from the internet. Open it safely?\n\nYes = read only; a harmful file cannot change your files (choose this if you do not know the sender)\nNo = open normally, with every tool\n\nYou are asked once per file"),
                Brand.Name, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return true;
            safe = answer == DialogResult.Yes;
            SafeView.Remember(file, safe.Value);
        }
        if (safe.Value) OpenRestricted(file);
        return safe.Value;
    }

    void OpenRestricted(string file)
    {
        // a failure to start is shown; it never falls back to opening normally
        string shown = SafeView.Key(file); // what the person is going to look at
        SafeView.Open(Application.ExecutablePath, file, code =>
        {
            if (code != SafeView.AskToTrust) return;
            try { BeginInvoke((Action)(() => Guard(() => AskToTrust(file, shown)))); }
            catch (InvalidOperationException) { } // this window is gone
        }, Handle);
    }

    // The restricted window can only ask for this question; the answer is given here, out of its reach.
    void AskToTrust(string file, string shown)
    {
        if (!File.Exists(file)) return;
        Restore();
        TopMost = true; // another program was in front
        TopMost = false;
        var answer = MessageBox.Show(this, Path.GetFileName(file) + "\n\n" + L.T("เชื่อถือไฟล์นี้และเปิดแบบปกติใช่ไหม\n\nใช้เครื่องมือได้ทุกอย่าง แต่จะไม่มีการป้องกันของโหมดปลอดภัย เลือกใช่เมื่อรู้จักคนส่งเท่านั้น",
            "Trust this file and open it normally?\n\nEvery tool will work, without the protection of safe view. Choose Yes only if you know the sender."),
            Brand.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        // no window is started again by itself, so a harmful file cannot keep this question coming back
        if (answer != DialogResult.Yes) { View.ShowToast(L.T("ไม่ได้เปิด ถ้าจะอ่านแบบปลอดภัย เปิดไฟล์อีกครั้ง", "Not opened. Open the file again to read it safely")); return; }
        if (SafeView.Key(file) != shown) { View.ShowToast(L.T("ไฟล์ถูกเปลี่ยนหลังจากที่ดู เปิดใหม่อีกครั้ง", "The file changed after you looked at it. Open it again")); return; }
        SafeView.Remember(file, false);
        Receive(file);
    }

    bool trustAsked;

    // In the restricted window: close and let the normal program put the question.
    void RequestTrust()
    {
        long parent;
        if (!long.TryParse(Environment.GetEnvironmentVariable("PDFREADER_PARENT"), out parent) || !SafeView.IsWindow(new IntPtr(parent)))
        {
            View.ShowToast(L.T("SilDF ถูกปิดไปแล้ว เปิดไฟล์นี้ใหม่แล้วกดอีกครั้ง", "SilDF was closed. Open the file again, then press this"));
            return;
        }
        trustAsked = true;
        Close();
    }

    // The restricted window only reads: nothing that writes, prints, opens other files or calls out.
    void LimitToReading()
    {
        AllowDrop = false;
        nav.Visible = false;
        body.Padding = new Padding(Theme.S(8), 0, Theme.S(8), Theme.S(8));
        foreach (Control bar in top.Controls)
        {
            var buttons = bar as FlowLayoutPanel;
            if (buttons == null) continue;
            for (int i = 1; i < buttons.Controls.Count; i++) buttons.Controls[i].Visible = false; // keeps the sidebar button
            buttons.Controls.Add(new Label { Text = L.T("โหมดปลอดภัย · อ่านได้อย่างเดียว", "Safe view · read only"), AutoSize = true, ForeColor = Theme.Draft, Margin = new Padding(Theme.S(12), Theme.S(9), Theme.S(12), 0) });
            buttons.Controls.Add(Button("\uE73E", L.T("เชื่อถือไฟล์นี้", "Trust this file"), L.T("เปิดแบบปกติเพื่อใช้เครื่องมือ", "Open normally to use the tools"), RequestTrust));
        }
    }

    // ---- tabs ----

    public int TabCount { get { return tabs.Count; } }

    // Stores what is on screen into its tab before showing something else.
    void Keep()
    {
        if (active < 0) return;
        SavePlace();
        var tab = tabs[active];
        tab.Doc = doc;
        tab.Stamp = shownStamp;
        tab.Draft = draftBar.Visible;
        tab.View = View.State;
    }

    public void Activate(int index)
    {
        if (index == active) return;
        Keep();
        Present(index, true);
    }

    void Present(int index, bool restore)
    {
        if (full) ToggleFullScreen();
        active = index;
        var tab = tabs[index];
        doc = tab.Doc;
        path = tab.Path;
        password = tab.Password;
        shownStamp = pendingStamp = tab.Stamp;
        draftBar.Visible = tab.Draft;
        Text = Path.GetFileName(path) + " - " + Brand.Name;
        welcome.Visible = false;
        top.Visible = strip.Visible = pill.Visible = search.Visible = true;
        Pages.Visible = wantSidebar;
        PlaceOverlays();
        if (searching) ShowSearch(false);
        if (restore) View.Restore(doc, tab.View);
        else View.SetDocument(doc);
        strip.Active = active;
        strip.Invalidate();
        View.Focus();
    }

    public void CloseTab(int index)
    {
        Keep();
        var tab = tabs[index];
        closed.Push(tab.Path);
        bool wasActive = index == active;
        if (wasActive) View.Clear(); // releases the pages before their document goes
        tabs.RemoveAt(index);
        Pdf.Close(tab.Doc);
        if (!wasActive)
        {
            if (index < active) active--;
            strip.Active = active;
            strip.Invalidate();
            return;
        }
        active = -1;
        if (tabs.Count > 0)
        {
            Present(Math.Min(index, tabs.Count - 1), true);
            return;
        }
        if (full) ToggleFullScreen();
        doc = IntPtr.Zero;
        path = password = null;
        Text = Brand.Name;
        top.Visible = strip.Visible = pill.Visible = draftBar.Visible = Pages.Visible = search.Visible = false;
        FillWelcome();
        welcome.Visible = true;
        PlaceOverlays();
    }

    static string Stamp(string file)
    {
        var info = new FileInfo(file);
        return info.Exists ? file + "|" + info.LastWriteTimeUtc.Ticks + ":" + info.Length : null;
    }

    // Reloads once the shown file (original or working copy) has changed and then stayed the same for one tick.
    string failedStamp; // a half-written file is retried only once it changes again

    void CheckForChange()
    {
        try { Reload(); }
        catch (IOException) { } // held by another program for a moment
        catch (UnauthorizedAccessException) { }
    }

    void Reload()
    {
        if (doc == IntPtr.Zero) return;
        string shown = Draft.Current(path), now = Stamp(shown);
        if (now == null || now == shownStamp) { pendingStamp = now; return; }
        if (now != pendingStamp) { pendingStamp = now; return; }
        if (now == failedStamp) return;
        if (SafeView.Unchecked(path))
        {
            failedStamp = now;
            View.ShowToast(L.T("ไฟล์ถูกแทนด้วยไฟล์จากอินเทอร์เน็ต ปิดแล้วเปิดใหม่", "The file was replaced by one from the internet. Close it and open it again"));
            return;
        }
        IntPtr next;
        try { next = Pdf.Open(shown, password); }
        catch (Exception) { failedStamp = now; return; } // still being written
        IntPtr old = doc;
        doc = next;
        shownStamp = now;
        draftBar.Visible = shown != path;
        View.ReloadDocument(doc);
        Pdf.Close(old);
        View.ShowToast(L.T("อัปเดตแล้ว", "Updated"));
    }

    // Lets the MCP server know which file and page the user is looking at.
    void Report(int page)
    {
        string text = path + "\n" + page;
        if (text == reported) return;
        try
        {
            File.WriteAllText(Path.Combine(Pdf.DataDir, "current.txt"), text);
            reported = text;
        }
        catch (IOException) { } // not important enough to interrupt reading
        catch (UnauthorizedAccessException) { }
    }

    void ShowPosition()
    {
        int page = View.CurrentPage + 1;
        zoomButton.Text = Math.Round(View.Zoom * 100) + "%";
        zoomButton.Invalidate();
        total.Text = "/ " + View.PageCount;
        Report(page);
        Pages.Sync();
        if (!pageField.Box.Focused) pageField.Box.Text = page.ToString();
    }

    public void FindNext() { Search(true); }
    public void FindPrevious() { Search(false); }

    void Search(bool forward)
    {
        string needle = findField.Box.Text;
        if (needle.Length == 0) return;
        UseWaitCursor = true;
        bool found = forward ? View.FindNext(needle) : View.FindPrevious(needle);
        UseWaitCursor = false;
        if (!found) View.ShowToast(View.HasText(View.CurrentPage) ? L.T("ไม่พบ \"", "Not found: \"") + needle + "\"" : L.T("หน้านี้เป็นภาพ ค้นหาข้อความไม่ได้ ใช้ปุ่ม AI > OCR", "This page is a picture and has no text to search. Use AI > OCR"));
    }

    public string SearchText
    {
        get { return findField.Box.Text; }
        set { findField.Box.Text = value; }
    }

    // ---- tools ----

    string AskSave(string name)
    {
        string folder = Path.GetDirectoryName(path);
        using (var dialog = new SaveFileDialog { Filter = "PDF|*.pdf", InitialDirectory = folder, FileName = Path.GetFileName(Pdf.FreeName(folder, name)), OverwritePrompt = false })
            return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    // The file on screen, for reading it again. Not if it was swapped for an unchecked download.
    string CurrentSource()
    {
        if (SafeView.Unchecked(path)) throw new IOException(L.T("ไฟล์ถูกแทนด้วยไฟล์จากอินเทอร์เน็ต ปิดแท็บแล้วเปิดใหม่", "The file was replaced by one from the internet. Close the tab and open it again"));
        return Draft.Current(path);
    }

    void Organize()
    {
        if (SafeView.Active) return;
        using (var form = new OrganizerForm(Path.GetFileNameWithoutExtension(path) + L.T(" (แก้ไข).pdf", " (edited).pdf")))
        {
            string before = Stamp(CurrentSource());
            form.Grid.Add(CurrentSource(), password);
            form.Forbidden = path;
            Finish(form, before);
        }
    }

    void MergeFiles()
    {
        if (SafeView.Active) return;
        using (var form = new OrganizerForm(L.T("รวมไฟล์.pdf", "merged.pdf")))
        {
            if (path != null)
            {
                form.Grid.Add(CurrentSource(), password);
                form.Forbidden = path;
            }
            form.Shown += (s, e) => form.BeginInvoke((Action)form.AddFiles);
            Finish(form, null);
        }
    }

    void Finish(OrganizerForm form, string usedDraft)
    {
        if (form.ShowDialog(this) != DialogResult.OK) return;
        // its pages are now in the new file, unless it was edited again while the organizer was open
        if (usedDraft != null && Stamp(CurrentSource()) == usedDraft) Draft.Discard(path);
        OpenFile(form.Output);
        View.ShowToast(L.T("บันทึกเป็นไฟล์ใหม่แล้ว", "Saved as a new file"));
    }

    void Split()
    {
        using (var dialog = new FolderBrowserDialog { Description = L.T("โฟลเดอร์ปลายทาง", "Destination folder") })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string source = CurrentSource(), folder = dialog.SelectedPath;
            if (Pdf.SplitNames(source, folder, View.PageCount).Exists(File.Exists))
            {
                folder = Pdf.FreeName(folder, Path.GetFileNameWithoutExtension(source) + L.T(" แยกหน้า", " split pages"));
                Directory.CreateDirectory(folder);
            }
            if (password != null && MessageBox.Show(this, L.T("ไฟล์นี้มีรหัสผ่าน แต่ไฟล์ที่แยกจะไม่มีรหัสผ่าน ทำต่อไหม", "This file has a password, but the split files will not have one. Continue?"), L.T("แยกหน้า", "Split pages"), MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            UseWaitCursor = true;
            int count = Pdf.Split(source, folder, password); // what is on screen
            UseWaitCursor = false;
            if (MessageBox.Show(this, L.T("แยกแล้ว ", "Split into ") + count + L.T(" ไฟล์ เปิดโฟลเดอร์ไหม", " files. Open the folder?"), L.T("แยกหน้า", "Split pages"), MessageBoxButtons.YesNo) == DialogResult.Yes)
                System.Diagnostics.Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + folder + "\"");
        }
    }

    // ---- keys ----

    protected override bool ProcessCmdKey(ref Message message, Keys key)
    {
        if (SafeView.Active && (key == (Keys.Control | Keys.O) || key == (Keys.Control | Keys.T) || key == (Keys.Control | Keys.Shift | Keys.T))) return true;
        if (key == (Keys.Control | Keys.O) || key == (Keys.Control | Keys.T)) { Guard(AskOpen); return true; }
        if (key == (Keys.Control | Keys.Shift | Keys.T)) { Guard(ReopenClosed); return true; }
        if (SafeView.Active && (key == (Keys.Control | Keys.O) || key == (Keys.Control | Keys.T) || key == (Keys.Control | Keys.Shift | Keys.T) || key == (Keys.Control | Keys.P))) return true;
        if (SafeView.Active && key == (Keys.Control | Keys.W)) { Close(); return true; }
        if (doc == IntPtr.Zero) return base.ProcessCmdKey(ref message, key);
        if (key == (Keys.Control | Keys.W)) { Guard(() => CloseTab(active)); return true; }
        if (key == (Keys.Control | Keys.Tab)) { Guard(() => Activate((active + 1) % tabs.Count)); return true; }
        if (key == (Keys.Control | Keys.Shift | Keys.Tab)) { Guard(() => Activate((active + tabs.Count - 1) % tabs.Count)); return true; }
        if (key == Keys.F4) { ToggleSidebar(); return true; }
        if (key == (Keys.Control | Keys.P)) { Guard(Print); return true; }
        if (!pageField.Box.Focused && !findField.Box.Focused)
        {
            if (key == (Keys.Control | Keys.C)) { Guard(View.CopySelection); return true; }
            if (key == (Keys.Control | Keys.A)) { Guard(() => View.SelectPage(View.CurrentPage)); return true; }
        }
        if (key == (Keys.Control | Keys.F)) { ShowSearch(true); return true; }
        if (key == Keys.Escape && searching) { ShowSearch(false); return true; }
        if (key == Keys.F3) { FindNext(); return true; }
        if (key == (Keys.Shift | Keys.F3)) { FindPrevious(); return true; }
        if (key == Keys.F11) { ToggleFullScreen(); return true; }
        if (key == Keys.Escape && full) { ToggleFullScreen(); return true; }
        if (key == (Keys.Alt | Keys.Left)) { View.GoBack(); return true; }
        if (key == (Keys.Control | Keys.I)) { ToggleNight(); return true; }
        if (key == (Keys.Control | Keys.Oemplus) || key == (Keys.Control | Keys.Add)) { View.SetZoom(View.Zoom * 1.2f); return true; }
        if (key == (Keys.Control | Keys.OemMinus) || key == (Keys.Control | Keys.Subtract)) { View.SetZoom(View.Zoom / 1.2f); return true; }
        if (key == Keys.PageDown) { View.ScrollBy(0, View.Height - Theme.S(40)); return true; }
        if (key == Keys.PageUp) { View.ScrollBy(0, Theme.S(40) - View.Height); return true; }
        if (!pageField.Box.Focused && !findField.Box.Focused)
        {
            if (key == Keys.Down) { View.ScrollBy(0, Theme.S(60)); return true; }
            if (key == Keys.Up) { View.ScrollBy(0, -Theme.S(60)); return true; }
            if (key == Keys.Right) { View.ScrollBy(Theme.S(60), 0); return true; }
            if (key == Keys.Left) { View.ScrollBy(-Theme.S(60), 0); return true; }
            if (key == Keys.Home) { View.GoToPage(0); return true; }
            if (key == Keys.End) { View.GoToPage(View.PageCount - 1); return true; }
        }
        return base.ProcessCmdKey(ref message, key);
    }

    // ---- background ----

    // Closing the window only hides it, so the next file opens instantly. Exit from the tray icon.
    void StayInBackground()
    {
        resident = true;
        var menu = new ContextMenuStrip();
        menu.Items.Add(L.T("เปิดหน้าต่าง", "Open window"), null, (s, e) => Restore());
        menu.Items.Add(L.T("ออกจากโปรแกรม", "Exit"), null, (s, e) => { quitting = true; Close(); });
        tray = new NotifyIcon { Icon = Icon, Text = Brand.Name, ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (s, e) => Restore();
    }

    void Restore()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    readonly Queue<string> incoming = new Queue<string>();

    // A modal dialog disables the window; changing the document then would redirect its action.
    void Receive(string file)
    {
        if (file != null) incoming.Enqueue(file);
        while (incoming.Count > 0 && IsWindowEnabled(Handle))
        {
            string next = incoming.Dequeue();
            Restore();
            if (next.Length == 0) continue;
            // the sender may have removed it already: a passing note is enough, not a box to close
            if (File.Exists(next)) Guard(() => OpenFile(next));
            else View.ShowToast(L.T("ไฟล์ถูกย้ายหรือลบไปแล้ว: ", "The file has been moved or deleted: ") + Path.GetFileName(next));
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SavePlace();
        if (resident && !quitting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            TellAboutTray();
        }
        base.OnFormClosing(e);
    }

    void TellAboutTray()
    {
        string told = Path.Combine(Pdf.DataDir, "tray-told.txt");
        if (tray == null || File.Exists(told)) return;
        tray.ShowBalloonTip(6000, Brand.Name + L.T(" ยังทำงานอยู่", " is still running"), L.T("เปิดครั้งต่อไปจะเร็วขึ้น ถ้าจะปิดจริง คลิกขวาที่ไอคอนนี้ > ออกจากโปรแกรม", "The next file opens faster. To quit, right-click this icon > Exit"), ToolTipIcon.Info);
        try { File.WriteAllText(told, ""); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        watcher.Dispose();
        if (tray != null) tray.Dispose();
        View.Clear();
        foreach (var tab in tabs) Pdf.Close(tab == (active < 0 ? null : tabs[active]) ? doc : tab.Doc);
        tabs.Clear();
        active = -1;
        doc = IntPtr.Zero;
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    public static void Setup()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f;
    }

    [STAThread]
    static void Main(string[] args)
    {
        int old;
        var reopen = new List<string>();
        if (args.Length > 1 && args[0] == "--restart" && int.TryParse(args[1], out old))
        {
            try { System.Diagnostics.Process.GetProcessById(old).WaitForExit(10000); }
            catch (ArgumentException) { } // already gone
            reopen = args.Skip(2).ToList();
            args = new string[0];
        }
        if (args.Length == 2 && args[0] == "--safe")
        {
            // a window of its own: no tray, no hand-over, closes for good
            SafeView.Active = true;
            Setup();
            var reader = new MainForm();
            reader.LimitToReading();
            string doubtful = Path.GetFullPath(args[1]);
            reader.Shown += (s, e) =>
            {
                reader.Guard(() => reader.OpenFile(doubtful));
                if (reader.TabCount == 0) reader.Close();
            };
            Application.Run(reader);
            if (reader.trustAsked) Environment.ExitCode = SafeView.AskToTrust;
            return;
        }
        string file = args.Length > 0 ? Path.GetFullPath(args[0]) : "";
        if (!Instance.IsFirst())
        {
            AllowSetForegroundWindow(-1);
            Instance.Send(file);
            return;
        }
        Setup();
        var form = new MainForm();
        form.StayInBackground();
        var handle = form.Handle; // needed before another start can send us a file
        Instance.Listen(received => form.BeginInvoke((Action)(() => form.Receive(received))));
        if (file.Length > 0) form.Shown += (s, e) => form.Guard(() => form.OpenFile(file));
        foreach (string tab in reopen) { string one = tab; form.Shown += (s, e) => form.Guard(() => form.OpenFile(one)); }
        Application.Run(form);
    }

    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
}
