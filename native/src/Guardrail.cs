using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

// Which paths the AI tools will touch.
public static class Guardrail
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, FileShare share, IntPtr security, FileMode mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint length, uint flags);

    // With 'root' set (the AI buttons do this) nothing outside that folder is reachable.
    // Without it, network and device paths are still refused so a document cannot send data away.
    public static void Check(string full, string root)
    {
        bool rooted = !string.IsNullOrEmpty(root);
        // refused before anything is opened, so no server is contacted
        if (!rooted && full.StartsWith("\\\\")) throw Network();
        if (rooted && !Inside(full, Path.GetFullPath(root))) throw Outside(root);
        string real = Resolve(full);
        if (rooted)
        {
            if (!Inside(real, Resolve(Path.GetFullPath(root)))) throw Outside(root);
        }
        else if (real.StartsWith("\\\\")) throw Network();
    }

    static bool Inside(string path, string folder) { return path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }

    static Exception Outside(string root) { return new UnauthorizedAccessException("Only files inside " + root + " can be used in this task."); }

    static Exception Network() { return new UnauthorizedAccessException("Network and device paths are not allowed."); }

    // The true location: the part that exists is resolved by Windows, the rest is added back.
    static string Resolve(string full)
    {
        string existing = full, rest = "";
        while (!File.Exists(existing) && !Directory.Exists(existing))
        {
            string parent = Path.GetDirectoryName(existing);
            if (string.IsNullOrEmpty(parent)) return full;
            rest = Path.Combine(Path.GetFileName(existing), rest);
            existing = parent;
        }
        // 0x02000000 lets a folder be opened too
        using (var handle = CreateFile(existing, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, FileMode.Open, 0x02000000, IntPtr.Zero))
        {
            var name = new StringBuilder(33000);
            if (handle.IsInvalid || GetFinalPathNameByHandle(handle, name, (uint)name.Capacity, 0) == 0)
                throw new UnauthorizedAccessException("Cannot check where this path leads: " + full);
            string real = name.ToString();
            if (real.StartsWith(@"\\?\UNC\")) real = @"\\" + real.Substring(8);
            else if (real.StartsWith(@"\\?\")) real = real.Substring(4);
            return rest.Length == 0 ? real : Path.Combine(real, rest);
        }
    }
}
