# SilDF

A small, fast PDF reader and page tool for Windows, with optional AI help through MCP.
I made it as a side project to have the tools I wanted on my own PC.

ภาษาไทย: โปรแกรมอ่าน PDF ขนาดเล็กบน Windows จัดหน้า รวม แยก บีบไฟล์ และให้ AI ช่วยแปลงเอกสารเป็น Word หรือ Excel ได้
หน้าจอเป็นภาษาไทยเมื่อ Windows เป็นภาษาไทย หรือกดสลับภาษาที่แถบด้านซ้าย

![SilDF](docs/screenshot.png)

## What it does

- Read: tabs, page sidebar, table of contents, search, night mode, Thai text copy fixes
- Pages: reorder, rotate, delete, merge, split, images to PDF
- Print, and compress to a size limit
- AI (optional): summarise, check before sending, OCR to Word, and pull the columns you choose into Excel or CSV
- MCP server so an AI app can read and arrange PDFs while you watch

Your original files are never overwritten. Every edit is saved as a new file.

## Download and run

1. Open [Releases](../../releases/latest) and download the `SilDF-....zip` file.
2. Right-click the zip, choose **Extract All**, and keep the folder somewhere permanent.
3. Double-click `SilDF.exe`. Nothing to install. Windows 10 or 11, 64-bit.

The program is not code-signed, so Windows SmartScreen may warn you the first time (**More info** > **Run anyway**).
The download is under 4 MB, about 7 MB once extracted.

## How to use

| To | Do this |
|---|---|
| Open a PDF | **Open file** (Ctrl+O), or drag it onto the window |
| Reorder, rotate, delete pages | **Organise** |
| Join files, or turn pictures into a PDF | **Merge files** / **Images to PDF** |
| Print, compress, split | **Tools** |
| Summarise, OCR to Word, extract to Excel | **AI** (needs Claude Code, or copy the request into your own AI app) |
| Add the right-click menu, or connect an AI app | **Connect** |
| Make it your default PDF reader | Windows Settings > Apps > Default apps > SilDF (after adding the right-click menu) |

**Extract to Excel:** type one column name per line, such as `Name` and `Score`. An example row is optional.
Tick **One row per line** for lists like bank statements, then **Start**.

**Files from the internet:** SilDF asks whether to open them in Safe view (read only). Press **Trust this file** there to use every tool. See [SECURITY.md](SECURITY.md).

To quit fully, right-click the SilDF icon near the clock and choose **Exit**.

## Build from source

Double-click `native\build.bat`. It uses the C# compiler that ships with Windows; the output is in `native\bin`.
`native\test.bat` builds and runs the tests (some are skipped if you have no PDF printer).

```
native/src      the program (C#, WinForms)
native/mcp      the MCP server
native/tests    tests
native/lib      PDFium and its licences
```

## AI features and your data

The AI features use an AI app you already have (the built-in buttons need Claude Code; other MCP apps can connect too).
Nothing is sent until you press a button or ask your AI app. What the AI reads, including page images, goes to that AI provider.

- The built-in buttons can reach only the folder of the file you opened.
- An app you connect yourself over MCP can read PDFs anywhere on your PC that you can, and create new files. Connect only apps you trust.
- A document can contain text written to mislead an AI. Check what it did.
- AI reading can be wrong. Check figures against the original.

## Known limits

- No editing of text inside a page, and no signing.
- Files made from a password-protected PDF have no password (you are warned first).
- Very large files can freeze the window for a moment while searching or splitting.

## Notes

Built with help from Claude (Anthropic).
PDFium comes from [pypdfium2](https://github.com/pypdfium2-team/pypdfium2) 5.16.1; its licences are in `native/lib/licenses`.
SilDF's own code is under the [MIT licence](LICENSE): use it, change it or build on it freely.
Please keep the credit: the licence requires the copyright line `Copyright (c) 2026 basilmushakij` to stay in every copy.
