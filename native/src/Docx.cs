using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Writes a real Word file from simple HTML (or plain text): headings, paragraphs, lists,
// tables, bold and italic. Pictures and exact page layout are not carried over.
public static class Docx
{
    const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    // Never overwrites: fails if the file is already there.
    public static void Save(string content, string output)
    {
        using (var memory = new MemoryStream())
        {
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                Add(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                    + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                    + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                    + "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>"
                    + "<Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/></Types>");
                Add(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
                Add(zip, "word/_rels/document.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                Add(zip, "word/styles.xml", Styles());
                Add(zip, "word/document.xml", "<w:document xmlns:w=\"" + W + "\"><w:body>" + Body(content)
                    + "<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1440\" w:right=\"1440\" w:bottom=\"1440\" w:left=\"1440\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>");
            }
            using (var file = new FileStream(output, FileMode.CreateNew)) memory.WriteTo(file);
        }
    }

    static void Add(ZipArchive zip, string name, string xml)
    {
        using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)))
            writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + xml);
    }

    static string Styles()
    {
        var s = new StringBuilder("<w:styles xmlns:w=\"" + W + "\"><w:docDefaults><w:rPrDefault><w:rPr>"
            + "<w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\" w:cs=\"Leelawadee UI\"/><w:sz w:val=\"22\"/><w:szCs w:val=\"22\"/>"
            + "</w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"120\"/></w:pPr></w:pPrDefault></w:docDefaults>");
        int[] sizes = { 36, 30, 26 };
        for (int i = 0; i < sizes.Length; i++)
            s.Append("<w:style w:type=\"paragraph\" w:styleId=\"Heading" + (i + 1) + "\"><w:name w:val=\"heading " + (i + 1) + "\"/>"
                + "<w:pPr><w:keepNext/><w:spacing w:before=\"240\"/><w:outlineLvl w:val=\"" + i + "\"/></w:pPr>"
                + "<w:rPr><w:b/><w:bCs/><w:sz w:val=\"" + sizes[i] + "\"/><w:szCs w:val=\"" + sizes[i] + "\"/></w:rPr></w:style>");
        return s.Append("</w:styles>").ToString();
    }

    // Turns the text into WordprocessingML paragraphs and tables.
    static string Body(string content)
    {
        if (!Regex.IsMatch(content, @"<(p|h[1-6]|div|table|ul|ol|br|html|body)\b", RegexOptions.IgnoreCase))
            content = "<p>" + WebUtility.HtmlEncode(content.Replace("\r", "")).Replace("\n", "</p><p>") + "</p>";
        content = Regex.Replace(content, @"<!--.*?-->|<(script|style|head)\b.*?</\1\s*>|<!DOCTYPE[^>]*>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        var body = new StringBuilder();
        var runs = new StringBuilder();
        var rows = new List<List<StringBuilder>>();
        StringBuilder cell = null;
        var lists = new Stack<int>(); // -1 for bullets, otherwise the last number used
        string style = null, prefix = "";
        int bold = 0, italic = 0, tables = 0;

        Action end = () =>
        {
            if (runs.Length == 0) return;
            (cell ?? body).Append("<w:p>" + (style == null ? "" : "<w:pPr><w:pStyle w:val=\"" + style + "\"/></w:pPr>") + runs + "</w:p>");
            runs.Clear();
        };

        foreach (Match m in Regex.Matches(content, @"<(/?)([a-zA-Z][a-zA-Z0-9]*)[^>]*>|[^<]+|<", RegexOptions.Singleline))
        {
            if (!m.Groups[2].Success)
            {
                string text = Clean(Regex.Replace(WebUtility.HtmlDecode(m.Value), @"[ \t\r\n]+", " "));
                if (runs.Length == 0) text = text.TrimStart(' ');
                if (text.Length == 0) continue;
                string look = (bold > 0 ? "<w:b/><w:bCs/>" : "") + (italic > 0 ? "<w:i/><w:iCs/>" : "");
                runs.Append("<w:r>" + (look.Length == 0 ? "" : "<w:rPr>" + look + "</w:rPr>") + "<w:t xml:space=\"preserve\">"
                    + WebUtility.HtmlEncode(prefix + text) + "</w:t></w:r>");
                prefix = "";
                continue;
            }
            bool closing = m.Groups[1].Value == "/";
            string tag = m.Groups[2].Value.ToLowerInvariant();
            if (tag == "b" || tag == "strong") bold = Math.Max(0, bold + (closing ? -1 : 1));
            else if (tag == "i" || tag == "em") italic = Math.Max(0, italic + (closing ? -1 : 1));
            else if (tag == "br") runs.Append("<w:r><w:br/></w:r>");
            else if (tag.Length == 2 && tag[0] == 'h' && char.IsDigit(tag[1]))
            {
                end();
                style = closing ? null : "Heading" + Math.Min(3, Math.Max(1, tag[1] - '0'));
            }
            else if (tag == "p" || tag == "div") end();
            else if (tag == "ul" || tag == "ol")
            {
                end();
                if (!closing) lists.Push(tag == "ul" ? -1 : 0);
                else if (lists.Count > 0) lists.Pop();
            }
            else if (tag == "li")
            {
                end();
                prefix = "";
                if (closing) continue;
                int number = lists.Count > 0 ? lists.Pop() : -1;
                if (number >= 0) number++;
                lists.Push(number);
                prefix = new string(' ', 4 * (lists.Count - 1)) + (number < 0 ? "\u2022 " : number + ". ");
            }
            else if (tag == "table")
            {
                end();
                if (!closing) { if (tables++ == 0) rows.Clear(); }
                else if (tables > 0 && --tables == 0)
                {
                    cell = null;
                    body.Append(Table(rows));
                }
            }
            else if (tables == 1 && tag == "tr") { end(); cell = null; if (!closing) rows.Add(new List<StringBuilder>()); }
            else if (tables == 1 && (tag == "td" || tag == "th"))
            {
                end();
                cell = null;
                bold = tag == "th" && !closing ? 1 : 0;
                if (closing) continue;
                if (rows.Count == 0) rows.Add(new List<StringBuilder>());
                rows[rows.Count - 1].Add(cell = new StringBuilder());
            }
        }
        end();
        if (tables > 0) body.Append(Table(rows)); // a table that was never closed is still kept
        return body.ToString();
    }

    static string Table(List<List<StringBuilder>> rows)
    {
        int columns = 0;
        foreach (var row in rows) columns = Math.Max(columns, row.Count);
        if (columns == 0) return "";
        var t = new StringBuilder("<w:tbl><w:tblPr><w:tblW w:w=\"5000\" w:type=\"pct\"/><w:tblBorders>");
        foreach (string side in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
            t.Append("<w:" + side + " w:val=\"single\" w:sz=\"4\" w:color=\"808080\"/>");
        t.Append("</w:tblBorders></w:tblPr><w:tblGrid>");
        for (int i = 0; i < columns; i++) t.Append("<w:gridCol w:w=\"" + 9026 / columns + "\"/>");
        t.Append("</w:tblGrid>");
        foreach (var row in rows)
        {
            if (row.Count == 0) continue;
            t.Append("<w:tr>");
            for (int i = 0; i < columns; i++)
                t.Append("<w:tc>" + (i < row.Count && row[i].Length > 0 ? row[i].ToString() : "<w:p/>") + "</w:tc>");
            t.Append("</w:tr>");
        }
        return t.Append("</w:tbl><w:p/>").ToString();
    }

    // XML cannot hold most control characters or half of a surrogate pair.
    static string Clean(string text)
    {
        var s = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) s.Append(c).Append(text[++i]);
            else if (c >= ' ' && !char.IsSurrogate(c) && c != '\uFFFE' && c != '\uFFFF') s.Append(c);
        }
        return s.ToString();
    }
}
