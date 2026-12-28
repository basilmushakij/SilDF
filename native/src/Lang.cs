using System;
using System.Globalization;
using System.IO;

// Two languages. It follows the Windows display language until the user picks one.
public static class L
{
    public static readonly bool Thai = Read();

    static string Setting { get { return Path.Combine(Pdf.DataDir, "language.txt"); } }

    static bool Read()
    {
        string passed = Environment.GetEnvironmentVariable("PDFREADER_LANG"); // for the safe view window
        if (passed == "th" || passed == "en") return passed == "th";
        try
        {
            if (File.Exists(Setting)) return File.ReadAllText(Setting) == "th";
        }
        catch (IOException) { } // only a preference
        catch (UnauthorizedAccessException) { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "th";
    }

    public static void Save(bool thai)
    {
        try { File.WriteAllText(Setting, thai ? "th" : "en"); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static string T(string thai, string english) { return Thai ? thai : english; }
}
