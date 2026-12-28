using System;
using System.IO;

// The program's own temporary and leftover files. User documents are never touched here.
public static class Housekeeping
{
    public static string Copy(string source)
    {
        string dir = Path.Combine(Pdf.DataDir, "work");
        Directory.CreateDirectory(dir);
        string copy = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pdf");
        File.Copy(source, copy);
        File.SetAttributes(copy, FileAttributes.Normal);
        return copy;
    }

    public static void Remove(string copy)
    {
        try { File.Delete(copy); }
        catch (IOException) { } // cleared next time
        catch (UnauthorizedAccessException) { }
    }

    public static void Clear()
    {
        foreach (string name in new[] { "drafts", "backups", "work", "ai" })
            try
            {
                string dir = Path.Combine(Pdf.DataDir, name);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        foreach (string name in new[] { "recent.txt", "current.txt", "pages.txt" }) Remove(Path.Combine(Pdf.DataDir, name));
    }
}
