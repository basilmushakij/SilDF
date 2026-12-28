# Security

SilDF is a personal side project. It has no formal audit and the program is not code-signed. Please report problems in [Issues](../../issues);
for something sensitive, open an issue that only asks how to contact me.

## What it does to stay safe

- Never overwrites your files.
- Links in a document open only for http, https and mailto, after asking.
- The built-in AI buttons can use only SilDF's own tools, limited to the folder of the open file.
- MCP refuses network paths, checks where links and junctions really lead, and only creates PDF, Word, Excel, CSV, Markdown and text files.
- No telemetry. SilDF itself sends nothing over the network.
- **Safe view:** for a PDF marked as coming from the internet, SilDF asks (once per file) whether to open it in a second, read-only window that runs at Windows low integrity. A harmful file there cannot change your files or startup settings. It **can still read files and use the network**, so this limits damage; it is not a full sandbox. **Trust this file** in that window asks the normal program to confirm before the file is opened with every tool.
- Safe view covers opening a file to read it. Adding a file in Organise or Merge, or reading it through MCP, is not restricted.

## What to be aware of

- PDF files are parsed by PDFium, inside the program, **without a sandbox** unless you choose Safe view. Keep SilDF up to date and be careful with files from people you do not know.
- The AI buttons can read every file in the open file's folder (and its subfolders). Keep private documents elsewhere.
- An AI app you connect yourself over MCP can read PDFs anywhere your account can.
- What an AI reads is sent to its provider.
- Recent file names, unsaved drafts and undo copies stay in `%LOCALAPPDATA%\PdfReader`. Clear them from **Tools > Clear history and drafts**.