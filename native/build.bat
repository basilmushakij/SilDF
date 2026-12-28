@echo off
rem Builds bin\SilDF.exe with the C# compiler that ships with Windows. Nothing is installed.
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist bin mkdir bin
"%CSC%" /nologo /codepage:65001 /target:winexe /win32icon:app.ico /platform:x64 /optimize+ /out:bin\SilDF.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll src\*.cs || exit /b 1
copy /y lib\pdfium.dll bin\ >nul || exit /b 1
"%CSC%" /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /out:bin\SilDF-mcp.exe /r:bin\SilDF.exe /r:System.Web.Extensions.dll mcp\*.cs || exit /b 1
echo Built bin\SilDF.exe and bin\SilDF-mcp.exe
