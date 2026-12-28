using System.Text;
using System.Text.RegularExpressions;

// Repairs what PDFs commonly do to Thai when its text is taken out.
public static class ThaiText
{
    // Old Windows Thai fonts keep shifted vowels and tone marks in a private range (U+F700-F71A).
    const string Private = "\u0E10\u0E34\u0E35\u0E36\u0E37\u0E48\u0E49\u0E4A\u0E4B\u0E4C\u0E48\u0E49\u0E4A\u0E4B\u0E4C\u0E0D\u0E31\u0E4D\u0E47\u0E48\u0E49\u0E4A\u0E4B\u0E4C\u0E38\u0E39\u0E3A";

    const string Marks = "\u0E31\u0E34-\u0E3A\u0E47-\u0E4E";

    public static string Fix(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var b = new StringBuilder(text.Replace("\uFFFE", "")); // PDFium's mark for a hyphen at a line break
        for (int i = 0; i < b.Length; i++)
            if (b[i] >= '\uF700' && b[i] <= '\uF71A') b[i] = Private[b[i] - '\uF700'];
        string s = b.ToString();
        // a space wedged between a letter and the mark that sits on it
        s = Regex.Replace(s, "(?<=[\u0E01-\u0E2E" + Marks + "]) +(?=[" + Marks + "])", "");
        // tone mark stored before the vowel underneath it
        s = Regex.Replace(s, "([\u0E48-\u0E4B])([\u0E31\u0E34-\u0E39\u0E47])", "$2$1");
        // sara am split into its ring and its tail, with or without a tone between
        s = Regex.Replace(s, "\u0E4D([\u0E48-\u0E4B]?) *\u0E32", "$1\u0E33");
        s = Regex.Replace(s, "([\u0E48-\u0E4B])\u0E4D *\u0E32", "$1\u0E33");
        return s;
    }
}
