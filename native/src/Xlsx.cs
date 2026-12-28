using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// A table given as CSV, written as a real Excel file or as a CSV that is safe to open.
public static class Xlsx
{
    public static List<List<string>> Parse(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        csv = csv.TrimStart('\uFEFF');
        for (int i = 0; i < csv.Length; i++)
        {
            char c = csv[i];
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < csv.Length && csv[i + 1] == '"') cell.Append(csv[++i]);
                else quoted = false;
            }
            else if (c == '"' && cell.Length == 0) quoted = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n')
            {
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = new List<string>();
            }
            else if (c != '\r') cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }

    // Amounts become numbers so they can be summed. Tax IDs, account and phone numbers
    // (a leading zero, or very long) stay text so no digit is changed.
    public static bool IsAmount(string value, out double number)
    {
        number = 0;
        string v = value.Trim();
        if (!Regex.IsMatch(v, @"^-?([0-9]{1,3}(,[0-9]{3})+|[0-9]+)(\.[0-9]+)?$")) return false;
        string digits = v.TrimStart('-').Replace(",", "");
        if (digits.Length > 1 && digits[0] == '0' && digits[1] != '.') return false;
        int whole = digits.IndexOf('.') < 0 ? digits.Length : digits.IndexOf('.');
        if (digits.Replace(".", "").Length > 15 || (whole > 11 && v.IndexOf(',') < 0)) return false;
        return double.TryParse(v.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    // Text from a document must never run as a formula when the CSV is opened in Excel.
    public static string SafeCsv(string csv)
    {
        var s = new StringBuilder();
        double number;
        foreach (var row in Parse(csv))
        {
            for (int i = 0; i < row.Count; i++)
            {
                string v = row[i];
                // line breaks and tabs could start a new cell in another reading of the file
                v = Regex.Replace(v, @"[\r\n\t]+", " ");
                if (Regex.IsMatch(v, @"^[\s""]*[=+\-@]") && !IsAmount(v, out number)) v = "'" + v;
                // Excel may split on ; (it follows the Windows list separator)
                v = Regex.Replace(v, @"(;[\s""]*)(?=[=+\-@])", "$1'");
                if (i > 0) s.Append(',');
                s.Append('"').Append(v.Replace("\"", "\"\"")).Append('"');
            }
            s.Append("\r\n");
        }
        return s.ToString();
    }

    // Never overwrites: fails if the file is already there.
    public static void Save(string csv, string output)
    {
        var rows = Parse(csv);
        if (rows.Count == 0) throw new ArgumentException("The table is empty");
        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string type = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

        using (var memory = new MemoryStream())
        {
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                Add(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                    + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                    + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"" + type + "sheet.main+xml\"/>"
                    + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"" + type + "worksheet+xml\"/>"
                    + "<Override PartName=\"/xl/styles.xml\" ContentType=\"" + type + "styles+xml\"/></Types>");
                Add(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"" + rel + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                Add(zip, "xl/workbook.xml", "<workbook xmlns=\"" + main + "\" xmlns:r=\"" + rel + "\"><sheets><sheet name=\"Data\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Add(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"" + rel + "/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                    + "<Relationship Id=\"rId2\" Type=\"" + rel + "/styles\" Target=\"styles.xml\"/></Relationships>");
                // style 0 plain, 1 bold heading, 2 amount with two decimals
                Add(zip, "xl/styles.xml", "<styleSheet xmlns=\"" + main + "\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>"
                    + "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>"
                    + "<borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"3\"><xf/>"
                    + "<xf fontId=\"1\" applyFont=\"1\"/><xf numFmtId=\"4\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>");
                Add(zip, "xl/worksheets/sheet1.xml", Sheet(rows, main));
            }
            using (var file = new FileStream(output, FileMode.CreateNew)) memory.WriteTo(file);
        }
    }

    static string Sheet(List<List<string>> rows, string main)
    {
        int columns = 0;
        foreach (var row in rows) columns = Math.Max(columns, row.Count);
        var s = new StringBuilder("<worksheet xmlns=\"" + main + "\"><sheetViews><sheetView workbookViewId=\"0\">"
            + "<pane ySplit=\"1\" topLeftCell=\"A2\" state=\"frozen\"/></sheetView></sheetViews><cols>");
        for (int c = 0; c < columns; c++)
        {
            int width = 10;
            foreach (var row in rows) if (c < row.Count) width = Math.Max(width, Math.Min(50, row[c].Length + 3));
            s.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + width + "\" customWidth=\"1\"/>");
        }
        s.Append("</cols><sheetData>");
        for (int r = 0; r < rows.Count; r++)
        {
            s.Append("<row r=\"" + (r + 1) + "\">");
            for (int c = 0; c < rows[r].Count; c++)
            {
                string value = rows[r][c], at = Column(c) + (r + 1);
                double number;
                // text is written as text, never as a formula
                if (r > 0 && IsAmount(value, out number))
                    s.Append("<c r=\"" + at + "\"" + (value.IndexOf('.') >= 0 || value.IndexOf(',') >= 0 ? " s=\"2\"" : "") + "><v>" + number.ToString("R", CultureInfo.InvariantCulture) + "</v></c>");
                else
                    s.Append("<c r=\"" + at + "\" t=\"inlineStr\"" + (r == 0 ? " s=\"1\"" : "") + "><is><t xml:space=\"preserve\">" + WebUtility.HtmlEncode(Clean(value)) + "</t></is></c>");
            }
            s.Append("</row>");
        }
        return s.Append("</sheetData></worksheet>").ToString();
    }

    static string Column(int index)
    {
        string name = "";
        for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
        return name;
    }

    static string Clean(string text)
    {
        return Regex.Replace(text, "[\x00-\x08\x0B\x0C\x0E-\x1F\uFFFE\uFFFF]", "");
    }

    static void Add(ZipArchive zip, string name, string xml)
    {
        using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)))
            writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + xml);
    }
}
