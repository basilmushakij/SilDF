using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The window frame: our own title bar with search in the middle, a side panel for the main
// actions and open files, and the document in a rounded card.
public partial class MainForm
{
    TitleBar titleBar;
    Panel nav, body, card;
    FlowLayoutPanel search;
    FlatButton maximize;

    void BuildTitleBar()
    {
        titleBar = new TitleBar { Dock = DockStyle.Top, Height = Theme.S(48), BackColor = Theme.Bar };
        var minimize = WindowButton("\uE921", L.T("ย่อ", "Minimise"), () => WindowState = FormWindowState.Minimized);
        maximize = WindowButton("\uE922", L.T("ขยาย", "Maximise"), () => WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized);
        var close = WindowButton("\uE8BB", L.T("ปิด", "Close"), Close);
        close.HoverColor = Color.FromArgb(196, 43, 28);
        titleBar.Controls.Add(minimize);
        titleBar.Controls.Add(maximize);
        titleBar.Controls.Add(close); // docked last, so it sits at the far right
        titleBar.Controls.Add(search);
        titleBar.SizeChanged += (s, e) => PlaceSearch();
    }

    FlatButton WindowButton(string glyph, string tip, Action action)
    {
        var button = Button(glyph, "", tip, action);
        button.Dock = DockStyle.Right;
        button.Width = Theme.S(46);
        button.TabStop = false;
        button.GlyphFont = Theme.Tiny;
        return button;
    }

    // The search box stays centred and gives way on narrow windows.
    void PlaceSearch()
    {
        if (titleBar == null) return;
        int buttons = Theme.S(46 * 3), mark = Theme.S(96);
        int extra = search.PreferredSize.Width - findField.Width;
        int room = titleBar.Width - buttons - mark - extra - Theme.S(16);
        findField.Narrow(Math.Max(Theme.S(90), Math.Min(Theme.S(380), room)));
        int width = search.PreferredSize.Width;
        int x = Math.Max(mark, Math.Min((titleBar.Width - width) / 2, titleBar.Width - buttons - width));
        search.Location = new Point(x, Theme.S(7));
    }

    void SwitchLanguage()
    {
        if (SafeView.Active) return;
        L.Save(!L.Thai);
        var arguments = "--restart " + System.Diagnostics.Process.GetCurrentProcess().Id;
        foreach (var tab in tabs) arguments += " \"" + tab.Path + "\"";
        SavePlace();
        System.Diagnostics.Process.Start(Application.ExecutablePath, arguments);
        quitting = true;
        Close();
    }

    // Actions on top, the open files in the middle, connections at the bottom.
    void BuildNav()
    {
        nav = new Panel { Dock = DockStyle.Left, Width = Theme.S(196), BackColor = Theme.Bar, Padding = new Padding(Theme.S(10), Theme.S(2), Theme.S(10), Theme.S(10)) };
        var header = new Panel { Dock = DockStyle.Top, Height = Theme.S(46) };
        var line = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Line };
        var title = new Label { Text = L.T("แท็บ", "Tabs"), Dock = DockStyle.Fill, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Theme.S(8), Theme.S(4), 0, 0) };
        var add = Button("\uE710", "", L.T("เปิดไฟล์ในแท็บใหม่ (Ctrl+T)", "Open a file in a new tab (Ctrl+T)"), AskOpen);
        add.Dock = DockStyle.Right;
        header.Controls.Add(title);
        header.Controls.Add(add);
        header.Controls.Add(line);

        connectButton = NavRow("\uE71B", L.T("เชื่อมต่อ", "Connect"), L.T("เชื่อมกับ AI และเมนูคลิกขวา", "Connect AI and the right-click menu"), ShowConnect);
        connectButton.Dock = DockStyle.Bottom;
        nav.Controls.Add(strip);
        var language = NavRow("\uE774", L.Thai ? "English" : "ภาษาไทย", L.Thai ? "Switch to English" : "เปลี่ยนเป็นภาษาไทย", SwitchLanguage);
        language.Dock = DockStyle.Bottom;
        nav.Controls.Add(language);
        nav.Controls.Add(connectButton);
        nav.Controls.Add(header);
        // docked in reverse: the last one added is at the top
        nav.Controls.Add(NavRow("\uE91B", L.T("รูปเป็น PDF", "Images to PDF"), L.T("ทำรูปถ่ายหลายรูปเป็นไฟล์เดียว", "Turn several pictures into one file"), PhotosToPdf));
        nav.Controls.Add(NavRow("\uE8C8", L.T("รวมไฟล์", "Merge files"), L.T("เอาหลายไฟล์มาต่อกันเป็นไฟล์ใหม่", "Join several files into a new one"), MergeFiles));
        nav.Controls.Add(NavRow("\uE8E5", L.T("เปิดไฟล์", "Open file"), "Ctrl+O", AskOpen));
    }

    FlatButton NavRow(string glyph, string text, string tip, Action action)
    {
        var row = Button(glyph, text, tip, action);
        row.AlignLeft = true;
        row.IconColor = Theme.Leaf;
        row.Dock = DockStyle.Top;
        row.Height = Theme.S(36);
        return row;
    }

    void BuildCard()
    {
        card = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bar, Padding = new Padding(0, 0, Theme.S(8), Theme.S(8)) };
        card.Controls.Add(View);
        card.Controls.Add(Pages);
        card.Controls.Add(draftBar);
        card.Controls.Add(top);
        body.Controls.Add(card);
        card.SizeChanged += (s, e) => RoundCard();
        body.Paint += (s, e) =>
        {
            if (full || card.Width < Theme.S(40)) return;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var edge = new Rectangle(card.Left - 1, card.Top - 1, card.Width + 1, card.Height + 1);
            using (var path = Theme.Round(edge, Theme.S(11)))
            using (var pen = new Pen(Theme.Line))
                e.Graphics.DrawPath(pen, path);
        };
    }

    void RoundCard()
    {
        var old = card.Region;
        card.Region = null;
        if (!full && card.Width > Theme.S(40) && card.Height > Theme.S(40))
            using (var path = Theme.Round(new Rectangle(Point.Empty, card.Size), Theme.S(10)))
                card.Region = new Region(path);
        if (old != null) old.Dispose();
        body.Invalidate();
    }

    // hides the frame for full screen, and brings it back
    void ShowFrame(bool on)
    {
        titleBar.Visible = on;
        nav.Visible = on && !SafeView.Active; // leaving full screen must not bring it back
        body.Padding = on ? new Padding(SafeView.Active ? Theme.S(8) : 0, 0, Theme.S(8), Theme.S(8)) : new Padding(0);
        RoundCard();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (nav == null) return;
        nav.Width = Theme.S(Width < Theme.S(820) ? 156 : 196);
        maximize.Text = "";
        maximize.Glyph = WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922";
    }

    // ---- the standard caption is removed, but dragging, snapping and resizing stay ----

    [StructLayout(LayoutKind.Sequential)] struct Edges { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);

    protected override void WndProc(ref Message m)
    {
        const int CalcSize = 0x83, HitTest = 0x84, Client = 1, Caption = 2, Top = 12, TopLeft = 13, TopRight = 14;
        if (m.Msg == CalcSize && m.WParam != IntPtr.Zero && FormBorderStyle != FormBorderStyle.None)
        {
            int top = ((Edges)Marshal.PtrToStructure(m.LParam, typeof(Edges))).Top;
            base.WndProc(ref m);
            var edges = (Edges)Marshal.PtrToStructure(m.LParam, typeof(Edges));
            // a maximized window hangs over the screen edge by the frame width
            edges.Top = top + (IsZoomed(m.HWnd) ? GetSystemMetrics(33) + GetSystemMetrics(92) : 0);
            Marshal.StructureToPtr(edges, m.LParam, false);
            return;
        }
        base.WndProc(ref m);
        if (m.Msg != HitTest || FormBorderStyle == FormBorderStyle.None || (int)m.Result != Client) return;
        long where = m.LParam.ToInt64();
        var point = PointToClient(new Point((short)(where & 0xFFFF), (short)((where >> 16) & 0xFFFF)));
        int grip = Theme.S(6);
        if (!IsZoomed(m.HWnd) && point.Y < grip)
            m.Result = (IntPtr)(point.X < grip * 2 ? TopLeft : point.X > ClientSize.Width - grip * 2 ? TopRight : Top);
        else if (titleBar != null && point.Y < titleBar.Height) m.Result = (IntPtr)Caption;
    }
}

// The bare parts of the title bar let the window underneath answer, so it can be dragged.
class TitleBar : Panel
{
    static readonly Font Word = new Font("Segoe UI Semibold", 10f);

    public TitleBar() { DoubleBuffered = true; }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int size = Theme.S(22);
        Brand.Draw(e.Graphics, Theme.S(16), (Height - size) / 2, size);
        TextRenderer.DrawText(e.Graphics, Brand.Name, Word, new Rectangle(Theme.S(44), 0, Theme.S(60), Height), Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x84 && (int)m.Result == 1) m.Result = (IntPtr)(-1); // transparent to the mouse
    }
}
