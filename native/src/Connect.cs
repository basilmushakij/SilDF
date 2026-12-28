using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

// Sets up (and removes) the links between this copy of the program and the rest of the PC.
// Everything is per user and only happens when a button is pressed.
public static class Connect
{
    const string Name = "pdf-reader";
    const string VerbKey = @"Software\Classes\SystemFileAssociations\.pdf\shell\SilDF";
    const string AppKey = @"Software\Classes\Applications\SilDF.exe";

    static string Folder { get { return AppDomain.CurrentDomain.BaseDirectory; } }
    public static string Server { get { return Path.Combine(Folder, "SilDF-mcp.exe"); } }

    // ---- live connections ----

    static string ClientDir
    {
        get
        {
            string dir = Path.Combine(Pdf.DataDir, "clients");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static void Announce(string client) { File.WriteAllText(Path.Combine(ClientDir, Process.GetCurrentProcess().Id + ".txt"), client); }

    public static void Leave()
    {
        try { File.Delete(Path.Combine(ClientDir, Process.GetCurrentProcess().Id + ".txt")); }
        catch (IOException) { }
    }

    // Names of the AI programs whose MCP server process is still alive.
    public static List<string> Live()
    {
        var names = new List<string>();
        try
        {
            var notes = Directory.GetFiles(ClientDir, "*.txt"); // before the processes, so a newcomer keeps its note
            var running = new HashSet<string>();
            foreach (var process in Process.GetProcessesByName("SilDF-mcp"))
                using (process) running.Add(process.Id.ToString());
            foreach (string note in notes)
                if (running.Contains(Path.GetFileNameWithoutExtension(note))) names.Add(File.ReadAllText(note));
                else File.Delete(note); // left behind by a process that was ended
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return names;
    }

    public static bool IsCode(string client) { return client.IndexOf("code", StringComparison.OrdinalIgnoreCase) >= 0; }
    public static bool IsDesktop(string client) { return !IsCode(client) && client.IndexOf("claude", StringComparison.OrdinalIgnoreCase) >= 0; }

    static string codeStamp;
    static bool codeAnswer;

    // Reads Claude Code's own settings; never writes them (that is left to its command).
    public static bool InClaudeCode()
    {
        string dir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        try
        {
            string file = Path.Combine(dir, ".claude.json");
            if (!File.Exists(file)) return false;
            string stamp = File.GetLastWriteTimeUtc(file).Ticks + "|" + file;
            if (stamp == codeStamp) return codeAnswer;
            codeStamp = stamp;
            codeAnswer = false;
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var settings = json.DeserializeObject(File.ReadAllText(file)) as Dictionary<string, object>;
            object servers, entry, command;
            if (settings == null || !settings.TryGetValue("mcpServers", out servers)) return false;
            var map = servers as Dictionary<string, object>;
            if (map == null || !map.TryGetValue(Name, out entry)) return false;
            var ours = entry as Dictionary<string, object>;
            return codeAnswer = ours != null && ours.TryGetValue("command", out command) && string.Equals(command as string, Server, StringComparison.OrdinalIgnoreCase);
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    // ---- Claude Desktop ----

    public static List<string> DesktopFolders()
    {
        var found = new List<string>();
        string normal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude");
        if (Directory.Exists(normal)) found.Add(normal);
        // the Microsoft Store version keeps its settings inside its package folder
        string packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
        if (Directory.Exists(packages))
            foreach (string package in Directory.GetDirectories(packages, "Claude_*"))
            {
                string inside = Path.Combine(package, @"LocalCache\Roaming\Claude");
                if (Directory.Exists(inside)) found.Add(inside);
            }
        return found;
    }

    static Dictionary<string, object> Read(string config)
    {
        if (!File.Exists(config)) return new Dictionary<string, object>();
        string text = File.ReadAllText(config);
        if (text.Trim().Length == 0) return new Dictionary<string, object>();
        try
        {
            var map = new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
            if (map != null) return map;
        }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        throw new IOException(L.T("อ่านไฟล์ตั้งค่าไม่ได้ จึงไม่แก้อะไร:\n", "The settings file cannot be read, so nothing was changed:\n") + config);
    }

    static Dictionary<string, object> Servers(Dictionary<string, object> settings)
    {
        object value;
        if (settings.TryGetValue("mcpServers", out value) && value != null)
        {
            var map = value as Dictionary<string, object>;
            if (map == null) throw new IOException(L.T("ส่วน mcpServers ในไฟล์ตั้งค่าผิดรูปแบบ จึงไม่แก้อะไร", "mcpServers in the settings file is not in the expected form, so nothing was changed"));
            return map;
        }
        var fresh = new Dictionary<string, object>();
        settings["mcpServers"] = fresh;
        return fresh;
    }

    public static bool HasServer(string config, string server)
    {
        try
        {
            object entry, command;
            if (!Servers(Read(config)).TryGetValue(Name, out entry)) return false;
            var map = entry as Dictionary<string, object>;
            return map != null && map.TryGetValue("command", out command) && string.Equals(command as string, server, StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException) { return false; }
    }

    // A "pdf-reader" entry that points somewhere else than this copy of the program.
    public static bool HasOtherServer(string config, string server)
    {
        try { return Servers(Read(config)).ContainsKey(Name) && !HasServer(config, server); }
        catch (IOException) { return false; }
    }

    // Adds or removes only our entry. The previous file is kept next to it.
    public static void SetServer(string config, string server)
    {
        var settings = Read(config);
        var servers = Servers(settings);
        if (server != null) servers[Name] = new Dictionary<string, object> { { "command", server } };
        else if (!servers.Remove(Name)) return;
        string temp = config + ".new";
        File.WriteAllText(temp, new JavaScriptSerializer().Serialize(settings), new UTF8Encoding(false));
        string backup = config + ".before-pdf-reader";
        if (File.Exists(config)) File.Replace(temp, config, File.Exists(backup) ? null : backup);
        else File.Move(temp, config);
    }

    public static string Snippet()
    {
        string path = new JavaScriptSerializer().Serialize(Server);
        return "{\r\n  \"mcpServers\": {\r\n    \"" + Name + "\": {\r\n      \"command\": " + path + "\r\n    }\r\n  }\r\n}";
    }

    // ---- Claude Code ----

    public static string System32(string name) { return Path.Combine(Environment.SystemDirectory, name); }

    public static string ClaudeCode()
    {
        foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            if (dir.Trim().Length == 0 || dir.Trim().IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(dir.Trim())) continue;
            foreach (string name in new[] { "claude.exe", "claude.cmd" })
                try
                {
                    string path = Path.Combine(dir.Trim(), name);
                    if (File.Exists(path)) return path;
                }
                catch (ArgumentException) { }
        }
        return null;
    }

    static int Run(string program, string arguments, out string output)
    {
        var start = new ProcessStartInfo(program, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        if (program.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
            start = new ProcessStartInfo(System32("cmd.exe"), "/s /c \"\"" + program + "\" " + arguments + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var process = Process.Start(start))
        {
            var errors = process.StandardError.ReadToEndAsync();
            var normal = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(60000))
            {
                process.Kill();
                throw new IOException(L.T("Claude Code ไม่ตอบ ลองใหม่อีกครั้ง", "Claude Code did not answer, try again"));
            }
            output = normal.Result + errors.Result;
            return process.ExitCode;
        }
    }

    public static void AddToClaudeCode(string claude)
    {
        string output;
        Run(claude, "mcp remove " + Name + " --scope user", out output); // fails harmlessly when absent
        if (Run(claude, "mcp add " + Name + " --scope user -- \"" + Server + "\"", out output) != 0)
            throw new IOException(L.T("เพิ่มเข้า Claude Code ไม่สำเร็จ:\n", "Could not add to Claude Code:\n") + output.Trim());
    }

    public static void RemoveFromClaudeCode(string claude)
    {
        string output;
        if (Run(claude, "mcp remove " + Name + " --scope user", out output) != 0)
            throw new IOException(L.T("เอาออกจาก Claude Code ไม่สำเร็จ:\n", "Could not remove from Claude Code:\n") + output.Trim());
    }

    // ---- right-click menu ----

    [DllImport("shell32.dll")] static extern void SHChangeNotify(int id, int flags, IntPtr a, IntPtr b);

    const string TypeName = "SilDF.pdf";
    const string TypeKey = @"Software\Classes\" + TypeName;
    const string OpenWithKey = @"Software\Classes\.pdf\OpenWithProgids";
    const string CapabilitiesKey = @"Software\SilDF\Capabilities";
    const string RegisteredKey = @"Software\RegisteredApplications";

    public static bool HasMenu()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(VerbKey + @"\command"))
            return key != null && ((key.GetValue("") as string) ?? "").IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static void SetMenu(bool on)
    {
        if (on)
        {
            string exe = Application.ExecutablePath, command = "\"" + exe + "\" \"%1\"";
            using (var key = Registry.CurrentUser.CreateSubKey(VerbKey))
            {
                key.SetValue("", L.T("เปิดด้วย ", "Open with ") + Brand.Name);
                key.SetValue("Icon", exe);
            }
            using (var key = Registry.CurrentUser.CreateSubKey(VerbKey + @"\command")) key.SetValue("", command);
            using (var key = Registry.CurrentUser.CreateSubKey(AppKey)) key.SetValue("FriendlyAppName", Brand.Name);
            using (var key = Registry.CurrentUser.CreateSubKey(AppKey + @"\shell\open\command")) key.SetValue("", command);
            using (var key = Registry.CurrentUser.CreateSubKey(AppKey + @"\SupportedTypes")) key.SetValue(".pdf", "");
            using (var key = Registry.CurrentUser.CreateSubKey(TypeKey)) key.SetValue("", L.T("เอกสาร PDF", "PDF document"));
            using (var key = Registry.CurrentUser.CreateSubKey(TypeKey + @"\DefaultIcon")) key.SetValue("", "\"" + exe + "\",0");
            using (var key = Registry.CurrentUser.CreateSubKey(TypeKey + @"\shell\open\command")) key.SetValue("", command);
            using (var key = Registry.CurrentUser.CreateSubKey(OpenWithKey)) key.SetValue(TypeName, "");
            using (var key = Registry.CurrentUser.CreateSubKey(CapabilitiesKey))
            {
                key.SetValue("ApplicationName", Brand.Name);
                key.SetValue("ApplicationDescription", L.T("อ่านและจัดการไฟล์ PDF", "Read and arrange PDF files"));
            }
            using (var key = Registry.CurrentUser.CreateSubKey(CapabilitiesKey + @"\FileAssociations")) key.SetValue(".pdf", TypeName);
            using (var key = Registry.CurrentUser.CreateSubKey(RegisteredKey)) key.SetValue(Brand.Name, CapabilitiesKey);
        }
        else
        {
            Registry.CurrentUser.DeleteSubKeyTree(VerbKey, false);
            Registry.CurrentUser.DeleteSubKeyTree(AppKey, false);
            Registry.CurrentUser.DeleteSubKeyTree(TypeKey, false);
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Brand.Name, false);
            using (var key = Registry.CurrentUser.OpenSubKey(OpenWithKey, true)) if (key != null) key.DeleteValue(TypeName, false);
            using (var key = Registry.CurrentUser.OpenSubKey(RegisteredKey, true)) if (key != null) key.DeleteValue(Brand.Name, false);
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }
}

public enum Link { Off, Ready, Live }

// Coloured dot and words: green = set up, bright green = an AI is connected this moment, grey = not.
class StatusLine : Control
{
    Link link;

    public StatusLine()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(Theme.S(300), Theme.S(22));
    }

    public void Set(Link value, string words)
    {
        if (value == link && words == Text) return;
        link = value;
        Text = words;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bar);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color color = link == Link.Off ? Theme.Muted : link == Link.Ready ? Theme.Ready : Theme.Ok;
        var dot = new Rectangle(Theme.S(2), (Height - Theme.S(9)) / 2, Theme.S(9), Theme.S(9));
        if (link == Link.Off)
            using (var pen = new Pen(color, Theme.S(1))) g.DrawEllipse(pen, dot);
        else
            using (var brush = new SolidBrush(color)) g.FillEllipse(brush, dot);
        if (link == Link.Live)
            using (var glow = new SolidBrush(Color.FromArgb(70, Theme.Ok))) g.FillEllipse(glow, Rectangle.Inflate(dot, Theme.S(3), Theme.S(3)));
        TextRenderer.DrawText(g, Text, Theme.Ui, new Rectangle(Theme.S(19), 0, Width - Theme.S(19), Height), color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

// One screen: each row says whether it is connected and offers the one thing to do about it.
public class ConnectForm : DarkForm
{
    int y = Theme.S(14);
    readonly List<Action> refreshers = new List<Action>();
    readonly Timer timer = new Timer { Interval = 1500 };

    public ConnectForm() : base(L.T("เชื่อมต่อ", "Connect"), 520, 372)
    {
        bool server = File.Exists(Connect.Server);
        var desktops = Connect.DesktopFolders();
        var configs = desktops.ConvertAll(d => Path.Combine(d, "claude_desktop_config.json"));
        Row("Claude Desktop",
            live => desktops.Count == 0 ? Tuple.Create(Link.Off, L.T("ไม่พบแอปในเครื่องนี้", "App not found on this PC"))
                : live.Exists(Connect.IsDesktop) ? Tuple.Create(Link.Live, L.T("กำลังเชื่อมต่ออยู่ตอนนี้", "Connected right now"))
                : configs.Exists(c => Connect.HasServer(c, Connect.Server)) ? Tuple.Create(Link.Ready, L.T("ตั้งค่าแล้ว · ปิดแอปให้สุดแล้วเปิดใหม่", "Set up · quit the app fully and reopen"))
                : Tuple.Create(Link.Off, L.T("ยังไม่เชื่อม", "Not connected")),
            () => server && desktops.Count > 0,
            on =>
            {
                if (on && configs.Exists(c => Connect.HasOtherServer(c, Connect.Server))
                    && MessageBox.Show(this, L.T("Claude Desktop มีการตั้งค่าชื่อ pdf-reader ของที่อื่นอยู่แล้ว ให้แทนที่ไหม", "Claude Desktop already has another pdf-reader entry. Replace it?"), Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                foreach (string c in configs) Connect.SetServer(c, on ? Connect.Server : null);
            });

        string claude = Connect.ClaudeCode();
        Row("Claude Code",
            live => claude == null ? Tuple.Create(Link.Off, L.T("ไม่พบในเครื่องนี้", "Not found on this PC"))
                : live.Exists(Connect.IsCode) ? Tuple.Create(Link.Live, L.T("กำลังเชื่อมต่ออยู่ตอนนี้", "Connected right now"))
                : Connect.InClaudeCode() ? Tuple.Create(Link.Ready, L.T("ตั้งค่าแล้ว · พร้อมใช้เมื่อเปิด Claude Code", "Set up · ready when Claude Code starts"))
                : Tuple.Create(Link.Off, L.T("ยังไม่เชื่อม", "Not connected")),
            () => server && claude != null,
            on => { if (on) Connect.AddToClaudeCode(claude); else Connect.RemoveFromClaudeCode(claude); });

        Row(L.T("เมนูคลิกขวาที่ไฟล์ PDF", "Right-click menu on PDF files"),
            live => Connect.HasMenu() ? Tuple.Create(Link.Ready, L.T("เพิ่มแล้ว", "Added")) : Tuple.Create(Link.Off, L.T("ยังไม่เพิ่ม", "Not added")),
            () => true, Connect.SetMenu, L.T("เพิ่ม", "Add"));

        var other = new Label { Text = L.T("AI ตัวอื่นที่รองรับ MCP", "Other AI apps with MCP"), AutoSize = true, Location = new Point(Theme.S(18), y) };
        var others = new StatusLine { Location = new Point(Theme.S(18), y + Theme.S(24)) };
        var copy = new FlatButton("\uE8C8", L.T("คัดลอกการตั้งค่า", "Copy settings")) { Outline = true };
        copy.Location = new Point(Theme.S(502) - copy.Width, y + Theme.S(8));
        copy.Click += (s, e) => Guard(() => { Clipboard.SetText(Connect.Snippet()); copy.Text = L.T("คัดลอกแล้ว", "Copied"); copy.Invalidate(); });
        refreshers.Add(() =>
        {
            bool live = Connect.Live().Exists(n => !Connect.IsCode(n) && !Connect.IsDesktop(n));
            others.Set(live ? Link.Live : Link.Off, live ? L.T("กำลังเชื่อมต่ออยู่ตอนนี้", "Connected right now") : L.T("ไม่มีตัวที่ต่ออยู่", "None connected"));
        });
        Controls.AddRange(new Control[] { other, others, copy });

        Controls.Add(new Label
        {
            Text = L.T("เมื่อเชื่อมแล้ว AI จะอ่านและจัดหน้า PDF ในเครื่องได้ ไฟล์เดิมไม่ถูกแก้\r\nข้อความหรือภาพของหน้าที่ AI อ่านจะถูกส่งไปยังผู้ให้บริการ AI", "A connected AI can read and arrange PDFs on this PC. Originals are not changed.\r\nThe text or page images it reads are sent to the AI provider"),
            ForeColor = Theme.Muted, AutoSize = true, MaximumSize = new Size(Theme.S(486), 0), Location = new Point(Theme.S(18), Theme.S(306))
        });
        RefreshAll();
        timer.Tick += (s, e) => RefreshAll();
        timer.Start();
    }

    void RefreshAll() { foreach (var refresh in refreshers) refresh(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }

    void Guard(Action action)
    {
        try { UseWaitCursor = true; action(); }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { UseWaitCursor = false; }
    }

    void Row(string title, Func<List<string>, Tuple<Link, string>> status, Func<bool> possible, Action<bool> set, string verb = null)
    {
        var name = new Label { Text = title, AutoSize = true, Location = new Point(Theme.S(18), y) };
        var state = new StatusLine { Location = new Point(Theme.S(18), y + Theme.S(24)) };
        var add = new FlatButton("", verb ?? L.T("เชื่อม", "Connect"), true) { Width = Theme.S(84) };
        var remove = new FlatButton("", L.T("เอาออก", "Remove")) { Width = Theme.S(84), Outline = true };
        add.Location = remove.Location = new Point(Theme.S(502) - add.Width, y + Theme.S(8));
        Link current = Link.Off;
        Action refresh = () =>
        {
            var now = status(Connect.Live());
            current = now.Item1;
            state.Set(now.Item1, now.Item2);
            add.Visible = current == Link.Off;
            remove.Visible = current != Link.Off;
            add.Enabled = remove.Enabled = possible();
        };
        add.Click += (s, e) => { Guard(() => set(true)); RefreshAll(); };
        remove.Click += (s, e) => { Guard(() => set(false)); RefreshAll(); };
        refreshers.Add(refresh);
        Controls.AddRange(new Control[] { name, state, add, remove });
        y += Theme.S(68);
    }
}
