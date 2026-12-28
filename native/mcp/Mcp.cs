// MCP server over stdio: one JSON-RPC message per line. Works on local PDF files only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

static class Mcp
{
    const int TextLimit = 60000;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    static int Main()
    {
        var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        string line;
        while ((line = input.ReadLine()) != null)
        {
            if (line.Trim().Length == 0) continue;
            var reply = new Dictionary<string, object> { { "jsonrpc", "2.0" }, { "id", null } };
            try
            {
                var message = Json.Deserialize<Dictionary<string, object>>(line);
                object id;
                if (!message.TryGetValue("id", out id)) continue; // notification
                reply["id"] = id;
                string method = Get(message, "method") as string;
                var args = Get(message, "params") as Dictionary<string, object> ?? new Dictionary<string, object>();
                if (method == "initialize")
                {
                    var client = Get(args, "clientInfo") as Dictionary<string, object>;
                    Connect.Announce((client == null ? null : Get(client, "name") as string) ?? "unknown");
                    reply["result"] = Map("protocolVersion", Get(args, "protocolVersion") ?? "2025-06-18",
                        "capabilities", Map("tools", Map()), "serverInfo", Map("name", "pdf-reader", "version", "1.0"));
                }
                else if (method == "ping") reply["result"] = Map();
                else if (method == "tools/list") reply["result"] = Map("tools", Tools());
                else if (method == "tools/call") reply["result"] = Call(args);
                else reply["error"] = Map("code", -32601, "message", "Method not found");
            }
            catch (Exception e)
            {
                reply["error"] = Map("code", -32700, "message", e.Message);
            }
            output.WriteLine(Json.Serialize(reply));
        }
        Connect.Leave();
        return 0;
    }

    static Dictionary<string, object> Map(params object[] pairs)
    {
        var map = new Dictionary<string, object>();
        for (int i = 0; i < pairs.Length; i += 2) map[(string)pairs[i]] = pairs[i + 1];
        return map;
    }

    static object Get(Dictionary<string, object> map, string key)
    {
        object value;
        return map.TryGetValue(key, out value) ? value : null;
    }

    // ---- tool list ----

    static object Text(string description) { return Map("type", "string", "description", description); }
    static object Number(string description) { return Map("type", "integer", "description", description); }

    static object Tool(string name, string description, string[] required, params object[] properties)
    {
        return Map("name", name, "description", description,
            "inputSchema", Map("type", "object", "properties", Map(properties), "required", required));
    }

    static object[] Tools()
    {
        var path = Text("Absolute path of the PDF file");
        var pages = Text("1-based pages, e.g. \"1,3,5-10\" or \"5-\"");
        var output = Text("Absolute path of the new file; must not exist yet");
        const string inPlace = " The original is never changed: edits go to a working copy that an open viewer shows at once, where the user saves it as a new file or cancels.";
        return new[]
        {
            Tool("pdf_current", "The file and page the user has open in SilDF right now.", new string[0]),
            Tool("pdf_info", "Page count of a PDF.", new[] { "path" }, "path", path),
            Tool("pdf_read_text", "Text of the pages. Scanned pages have no text.", new[] { "path" }, "path", path, "pages", pages),
            Tool("pdf_page_image", "Picture of one page. Use it to OCR scanned pages or when pdf_read_text returns nothing or garbled text: read the image yourself.", new[] { "path", "page" }, "path", path, "page", Number("1-based page")),
            Tool("pdf_save_text", "Save text you produced (OCR result, conversion) as a new .docx, .xlsx, .txt, .md, .csv or .html file. For .xlsx, pass the table as CSV with a header row. For .docx, pass simple HTML (h1-h3, p, ul, ol, li, table, b, i).", new[] { "output", "text" }, "output", output, "text", Text("Content of the file")),
            Tool("pdf_reorder_pages", "Keep the listed pages in the listed order; pages not listed are removed." + inPlace, new[] { "path", "order" }, "path", path, "order", pages),
            Tool("pdf_delete_pages", "Delete pages." + inPlace, new[] { "path", "pages" }, "path", path, "pages", pages),
            Tool("pdf_rotate_pages", "Rotate pages clockwise." + inPlace, new[] { "path", "pages", "degrees" }, "path", path, "pages", pages, "degrees", Number("90, 180 or 270")),
            Tool("pdf_insert_pages", "Insert pages from another PDF." + inPlace, new[] { "path", "from_path", "at" },
                "path", path, "from_path", Text("Absolute path of the source PDF"), "from_pages", pages, "at", Number("Insert before this page; page count + 1 appends")),
            Tool("pdf_undo", "Undo the last change to the working copy.", new[] { "path" }, "path", path),
            Tool("pdf_save", "Save the working copy as a new file (only if the user asks; they can also press the button in the viewer).", new[] { "path", "output" }, "path", path, "output", output),
            Tool("pdf_open", "Show a PDF in SilDF, for example a file you just merged or extracted.", new[] { "path" }, "path", path),
            Tool("pdf_merge", "Join several PDFs into a new file.", new[] { "inputs", "output" },
                "inputs", Map("type", "array", "items", Map("type", "string"), "description", "Absolute paths, in order"), "output", output),
            Tool("pdf_extract_pages", "Save some pages as a new file.", new[] { "path", "pages", "output" }, "path", path, "pages", pages, "output", output)
        };
    }

    // ---- tool calls ----

    static string Required(Dictionary<string, object> args, string key)
    {
        string value = Get(args, key) as string;
        if (string.IsNullOrEmpty(value)) throw new ArgumentException("Missing argument: " + key);
        return value;
    }

    static string FilePath(string value)
    {
        if (!Path.IsPathRooted(value)) throw new ArgumentException("Use an absolute path: " + value);
        string full = Path.GetFullPath(value);
        Guardrail.Check(full, Environment.GetEnvironmentVariable("PDFREADER_ROOT"));
        return full;
    }

    static string NewFile(string value)
    {
        string path = FilePath(value);
        if (File.Exists(path)) throw new IOException("Output already exists: " + path);
        return path;
    }

    static string NewPdf(string value)
    {
        string path = NewFile(value);
        if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Output must end in .pdf");
        return path;
    }

    static object Call(Dictionary<string, object> request)
    {
        try
        {
            var args = Get(request, "arguments") as Dictionary<string, object> ?? new Dictionary<string, object>();
            string name = Get(request, "name") as string;
            if (name == "pdf_page_image") return PageImage(args);
            string answer = Run(name, args);
            return Map("content", new[] { Map("type", "text", "text", answer) });
        }
        catch (Exception e)
        {
            return Map("content", new[] { Map("type", "text", "text", e.Message) }, "isError", true);
        }
    }

    static object PageImage(Dictionary<string, object> args)
    {
        IntPtr doc = Pdf.Open(Draft.Current(FilePath(Required(args, "path"))), null);
        try
        {
            int page = Convert.ToInt32(Get(args, "page")), count = Pdf.Count(doc);
            if (page < 1 || page > count) throw new ArgumentException("Page must be 1 to " + count);
            string png = Convert.ToBase64String(Pdf.PageImage(doc, page - 1, 2000));
            return Map("content", new[] { Map("type", "image", "data", png, "mimeType", "image/png") });
        }
        finally { Pdf.Close(doc); }
    }

    static string SaveText(Dictionary<string, object> args)
    {
        string output = NewFile(Required(args, "output"));
        string content = Required(args, "text");
        string kind = Path.GetExtension(output).ToLowerInvariant();
        if (kind != ".docx" && kind != ".xlsx" && kind != ".txt" && kind != ".md" && kind != ".csv" && kind != ".html")
            throw new ArgumentException("Output must end in .docx, .xlsx, .txt, .md, .csv or .html");
        if (kind == ".docx")
        {
            Docx.Save(content, output);
            return "Saved " + output;
        }
        if (kind == ".xlsx")
        {
            Xlsx.Save(content, output);
            return "Saved " + output;
        }
        if (kind == ".csv") content = Xlsx.SafeCsv(content);
        // with BOM so Thai text opens correctly in Windows programs
        using (var writer = new StreamWriter(new FileStream(output, FileMode.CreateNew), new UTF8Encoding(true)))
            writer.Write(content);
        return "Saved " + output;
    }

    // The viewer hands the file to its running window by itself.
    static void Show(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("File not found: " + path);
        string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SilDF.exe");
        Process.Start(new ProcessStartInfo(exe, "\"" + path + "\"") { UseShellExecute = true });
    }

    static string Run(string name, Dictionary<string, object> args)
    {
        if (name == "pdf_save_text") return SaveText(args);
        if (name == "pdf_current")
        {
            string file = Path.Combine(Pdf.DataDir, "current.txt");
            if (!File.Exists(file)) return "No file has been opened in SilDF yet.";
            var lines = File.ReadAllText(file).Split('\n');
            return "path: " + lines[0] + "\npage: " + lines[1] + "\n(last file shown; the viewer may have been closed since)";
        }
        if (name == "pdf_merge")
        {
            var list = Get(args, "inputs") as IEnumerable;
            if (list == null) throw new ArgumentException("Missing argument: inputs");
            var inputs = new List<string>();
            foreach (object item in list) inputs.Add(FilePath((string)item));
            string output = NewPdf(Required(args, "output"));
            Pdf.Merge(inputs, output);
            return "Saved " + output + " (" + Pdf.PageCount(output) + " pages)";
        }

        string path = FilePath(Required(args, "path"));
        switch (name)
        {
            case "pdf_info": return "pages: " + Pdf.PageCount(Draft.Current(path));
            case "pdf_read_text": return ReadText(Draft.Current(path), Get(args, "pages") as string);
            case "pdf_reorder_pages": return Edit(path, copy => Pdf.Arrange(copy, Required(args, "order")));
            case "pdf_delete_pages": return Edit(path, copy => Pdf.DeletePages(copy, Required(args, "pages")));
            case "pdf_rotate_pages": return Edit(path, copy => Pdf.Rotate(copy, Required(args, "pages"), Convert.ToInt32(Get(args, "degrees"))));
            case "pdf_insert_pages":
                return Edit(path, copy => Pdf.Insert(copy, FilePath(Required(args, "from_path")), Get(args, "from_pages") as string, Convert.ToInt32(Get(args, "at"))));
            case "pdf_undo":
                using (Draft.Lock(path))
                {
                    if (!Draft.Exists(path)) throw new InvalidOperationException("There is no working copy to undo.");
                    return Done(Pdf.Undo(Draft.PathFor(path)));
                }
            case "pdf_save":
                if (!Draft.Exists(path)) throw new InvalidOperationException("There are no unsaved changes.");
                string saved = NewPdf(Required(args, "output"));
                Draft.Commit(path, saved);
                if (Process.GetProcessesByName("SilDF").Length > 0) Show(saved);
                return "Saved " + saved;
            case "pdf_open":
                Show(path);
                return "Opened in SilDF: " + path;
            case "pdf_extract_pages":
                string output = NewPdf(Required(args, "output"));
                Pdf.Extract(Draft.Current(path), Required(args, "pages"), output, null);
                return "Saved " + output;
            default: throw new ArgumentException("Unknown tool: " + name);
        }
    }

    static string Done(int pages) { return "Working copy now has " + pages + " pages. The original is unchanged."; }

    static string Edit(string original, Func<string, int> change)
    {
        using (Draft.Lock(original))
        {
            bool isNew = !Draft.Exists(original);
            try { return Done(change(Draft.Ensure(original))); }
            catch (Exception)
            {
                if (isNew) Draft.Discard(original); // a failed first edit leaves nothing behind
                throw;
            }
        }
    }

    static string ReadText(string path, string range)
    {
        IntPtr doc = Pdf.Open(path, null);
        try
        {
            int count = Pdf.PageCount(path);
            var result = new StringBuilder();
            foreach (int page in Pdf.ParseRange(string.IsNullOrEmpty(range) ? "1-" : range, count))
            {
                result.Append("--- page ").Append(page + 1).Append(" ---\n").Append(Pdf.Text(doc, page)).Append('\n');
                if (result.Length > TextLimit)
                {
                    result.Length = TextLimit;
                    result.Append("\n[cut here; ask for fewer pages]");
                    break;
                }
            }
            return result.ToString();
        }
        finally { Pdf.Close(doc); }
    }
}
