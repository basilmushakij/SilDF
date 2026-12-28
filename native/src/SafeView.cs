using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

// Opens a doubtful file in a second copy of the program that runs at Windows "low integrity":
// it can read, but Windows stops it from changing the person's files, registry or startup items,
// and from talking to the normal window. It does not stop reading or network access.
public static class SafeView
{
    public static bool Active; // this process is the restricted one
    // a restricted process may not inspect other processes, but it can tell whether a window still exists
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
    // the restricted window ends with this to say "ask the person whether to trust the file"
    public const int AskToTrust = 86;

    // ---- did the file come from the internet? ----

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, FileShare share, IntPtr security, FileMode mode, uint flags, IntPtr template);

    // Browsers and mail programs leave this mark (zone 3 is the internet, 4 is restricted).
    // Anything unclear counts as from the internet, so the person is asked.
    public static bool FromInternet(string file)
    {
        // the long form keeps Windows from "tidying" the name into a different file
        string full = Path.GetFullPath(file);
        string exact = full.StartsWith(@"\\?\") ? full : full.StartsWith(@"\\") ? @"\\?\UNC\" + full.Substring(2) : @"\\?\" + full;
        var handle = CreateFile(exact + ":Zone.Identifier", 0x80000000, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            // no such stream, or a drive that has no streams at all
            int error = Marshal.GetLastWin32Error();
            return error != 2 && error != 3 && error != 123;
        }
        try
        {
            using (var reader = new StreamReader(new FileStream(handle, FileAccess.Read)))
            {
                var buffer = new char[4096];
                int length = reader.ReadBlock(buffer, 0, buffer.Length);
                return length == buffer.Length || !LocalZone(new string(buffer, 0, length)); // longer than any real mark: ask
            }
        }
        catch (IOException) { return true; }
    }

    // True only for a mark that says, once and clearly, this computer, the local network or a trusted site.
    static bool LocalZone(string mark)
    {
        bool inside = false;
        var zones = new List<string>();
        foreach (string raw in mark.Split('\r', '\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("[")) inside = string.Equals(line, "[ZoneTransfer]", StringComparison.OrdinalIgnoreCase);
            else if (inside && Regex.IsMatch(line, @"^ZoneId\s*=", RegexOptions.IgnoreCase)) zones.Add(line.Substring(line.IndexOf('=') + 1).Trim());
        }
        return zones.Count == 1 && (zones[0] == "0" || zones[0] == "1" || zones[0] == "2");
    }

    // From the internet and not (or no longer) cleared to be opened normally.
    public static bool Unchecked(string file) { return !Active && File.Exists(file) && FromInternet(file) && Remembered(file) != false; }

    // ---- what the person answered last time ----

    static string Choices { get { return Path.Combine(Pdf.DataDir, "trust.txt"); } }

    // A file that has changed since is a new file.
    public static string Key(string file)
    {
        var info = new FileInfo(file);
        return Pdf.Key(file) + ":" + info.LastWriteTimeUtc.Ticks + ":" + info.Length;
    }

    // true = open safely, false = open normally, null = never asked
    public static bool? Remembered(string file)
    {
        try
        {
            if (!File.Exists(Choices)) return null;
            string key = Key(file) + "\t";
            foreach (string line in File.ReadAllLines(Choices))
                if (line.StartsWith(key)) return line.EndsWith("safe");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    public static void Remember(string file, bool safe)
    {
        try
        {
            var lines = new List<string> { Key(file) + "\t" + (safe ? "safe" : "normal") };
            if (File.Exists(Choices))
                foreach (string line in File.ReadAllLines(Choices))
                    if (lines.Count < 500 && !line.StartsWith(Pdf.Key(file) + ":")) lines.Add(line);
            File.WriteAllLines(Choices, lines.ToArray());
        }
        catch (IOException) { } // asked again next time
        catch (UnauthorizedAccessException) { }
    }

    // ---- the restricted process ----

    [StructLayout(LayoutKind.Sequential)] struct Label { public IntPtr Sid; public uint Attributes; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public int X, Y, Width, Height, XChars, YChars, Fill, Flags;
        public short Show, Reserved2;
        public IntPtr Reserved3, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)] struct Started { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr security, int level, int type, out IntPtr copy);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool ConvertStringSidToSid(string text, out IntPtr sid);
    [DllImport("advapi32.dll")] static extern int GetLengthSid(IntPtr sid);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(IntPtr token, int kind, ref Label label, int length);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcessAsUser(IntPtr token, string program, StringBuilder command, IntPtr process, IntPtr thread, bool inherit, uint flags, IntPtr environment, string folder, ref Startup startup, out Started started);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

    // Starts a program at low integrity and gives back its process id. Throws if Windows refuses,
    // so a doubtful file is never opened unprotected by accident.
    public static int Launch(string program, string arguments, Action<int> ended = null)
    {
        IntPtr token = IntPtr.Zero, low = IntPtr.Zero, sid = IntPtr.Zero;
        try
        {
            // duplicate, query, adjust, assign
            if (!OpenProcessToken(GetCurrentProcess(), 0x2 | 0x8 | 0x80 | 0x1, out token)) throw new Win32Exception();
            if (!DuplicateTokenEx(token, 0x2000000, IntPtr.Zero, 2, 1, out low)) throw new Win32Exception();
            if (!ConvertStringSidToSid("S-1-16-4096", out sid)) throw new Win32Exception(); // low integrity
            var label = new Label { Sid = sid, Attributes = 0x20 };
            if (!SetTokenInformation(low, 25, ref label, Marshal.SizeOf(label) + GetLengthSid(sid))) throw new Win32Exception();
            var startup = new Startup();
            startup.Size = Marshal.SizeOf(startup);
            Started started;
            var command = new StringBuilder("\"" + program + "\" " + arguments);
            if (!CreateProcessAsUser(low, program, command, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, Environment.SystemDirectory, ref startup, out started)) throw new Win32Exception();
            CloseHandle(started.Thread);
            if (ended == null) CloseHandle(started.Process);
            else
            {
                IntPtr process = started.Process;
                new Thread(() =>
                {
                    uint code;
                    WaitForSingleObject(process, 0xFFFFFFFF);
                    bool known = GetExitCodeProcess(process, out code);
                    CloseHandle(process);
                    if (known) ended(unchecked((int)code));
                }) { IsBackground = true }.Start();
            }
            return started.ProcessId;
        }
        finally
        {
            if (sid != IntPtr.Zero) LocalFree(sid);
            if (low != IntPtr.Zero) CloseHandle(low);
            if (token != IntPtr.Zero) CloseHandle(token);
        }
    }

    public static int Open(string program, string file, Action<int> ended = null, IntPtr window = default(IntPtr))
    {
        // the one place a low process may write
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow\SilDF");
        Directory.CreateDirectory(data);
        string before = Environment.GetEnvironmentVariable("PDFREADER_DATA");
        Environment.SetEnvironmentVariable("PDFREADER_DATA", data); // the child inherits both
        Environment.SetEnvironmentVariable("PDFREADER_LANG", L.Thai ? "th" : "en");
        Environment.SetEnvironmentVariable("PDFREADER_PARENT", window.ToInt64().ToString());
        try { return Launch(program, "--safe \"" + file + "\"", ended); }
        finally
        {
            Environment.SetEnvironmentVariable("PDFREADER_DATA", before);
            Environment.SetEnvironmentVariable("PDFREADER_LANG", null);
            Environment.SetEnvironmentVariable("PDFREADER_PARENT", null);
        }
    }
}
