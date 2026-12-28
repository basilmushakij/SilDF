# Builds the zip to hand to someone else: the program, its engine, licences and a short guide.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
& "$PSScriptRoot\build.bat"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$stage = Join-Path $PSScriptRoot 'dist\SilDF'
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force "$stage\licenses" | Out-Null
Copy-Item bin\SilDF.exe, bin\SilDF-mcp.exe, bin\pdfium.dll $stage
Copy-Item 'lib\licenses\*' "$stage\licenses" -Recurse
Copy-Item FRIEND-README.txt "$stage\อ่านก่อน.txt"
$zip = Join-Path $PSScriptRoot ('dist\SilDF-' + (Get-Date -Format 'yyyyMMdd') + '.zip')
Compress-Archive -Path $stage -DestinationPath $zip -Force
"Made $zip"
