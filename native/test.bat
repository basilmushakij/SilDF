@echo off
cd /d "%~dp0"
call "%~dp0build.bat" || exit /b 1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /platform:x64 /out:bin\Tests.exe /r:bin\SilDF.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll tests\Tests.cs || exit /b 1
bin\Tests.exe %*
