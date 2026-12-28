using System;
using System.IO;

// Which paths the AI tools will touch.
public static class Guardrail
{
    // With 'root' set (the AI buttons do this) nothing outside that folder is reachable.
    // Without it, network and device paths are still refused so a document cannot send data away.
    public static void Check(string full, string root)
    {
        if (!string.IsNullOrEmpty(root))
        {
            string inside = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            if (!full.StartsWith(inside, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Only files inside " + root + " can be used in this task.");
        }
        else if (full.StartsWith("\\\\"))
            throw new UnauthorizedAccessException("Network and device paths are not allowed.");
    }
}
