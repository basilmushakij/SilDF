# Adds "open with SilDF" to the right-click menu of PDF files, for the current user only.
# Run again after moving the folder. Undo with unregister-menu.ps1. The default PDF app is not changed.
$exe = Join-Path $PSScriptRoot 'bin\SilDF.exe'
if (-not (Test-Path $exe)) { throw 'Run build.bat first.' }
$command = '"' + $exe + '" "%1"'
$classes = 'HKCU:\Software\Classes'

$verb = "$classes\SystemFileAssociations\.pdf\shell\SilDF"
New-Item "$verb\command" -Force | Out-Null
Set-ItemProperty -LiteralPath $verb -Name '(default)' -Value 'Open with SilDF'
Set-ItemProperty -LiteralPath $verb -Name 'Icon' -Value $exe
Set-ItemProperty -LiteralPath "$verb\command" -Name '(default)' -Value $command

# also list it under Windows' own "Open with"
$app = "$classes\Applications\SilDF.exe"
New-Item "$app\shell\open\command" -Force | Out-Null
New-Item "$app\SupportedTypes" -Force | Out-Null
Set-ItemProperty -LiteralPath $app -Name 'FriendlyAppName' -Value 'SilDF'
Set-ItemProperty -LiteralPath "$app\shell\open\command" -Name '(default)' -Value $command
Set-ItemProperty -LiteralPath "$app\SupportedTypes" -Name '.pdf' -Value ''

# offer it under Settings > Default apps (Windows lets only the user pick the default)
$type = "$classes\SilDF.pdf"
New-Item "$type\shell\open\command" -Force | Out-Null
New-Item "$type\DefaultIcon" -Force | Out-Null
Set-ItemProperty -LiteralPath $type -Name '(default)' -Value 'PDF document'
Set-ItemProperty -LiteralPath "$type\DefaultIcon" -Name '(default)' -Value ('"' + $exe + '",0')
Set-ItemProperty -LiteralPath "$type\shell\open\command" -Name '(default)' -Value $command
if (-not (Test-Path "$classes\.pdf\OpenWithProgids")) { New-Item "$classes\.pdf\OpenWithProgids" -Force | Out-Null }
Set-ItemProperty -LiteralPath "$classes\.pdf\OpenWithProgids" -Name 'SilDF.pdf' -Value ''
$capabilities = 'HKCU:\Software\SilDF\Capabilities'
New-Item "$capabilities\FileAssociations" -Force | Out-Null
Set-ItemProperty -LiteralPath $capabilities -Name 'ApplicationName' -Value 'SilDF'
Set-ItemProperty -LiteralPath $capabilities -Name 'ApplicationDescription' -Value 'Read and arrange PDF files'
Set-ItemProperty -LiteralPath "$capabilities\FileAssociations" -Name '.pdf' -Value 'SilDF.pdf'
if (-not (Test-Path 'HKCU:\Software\RegisteredApplications')) { New-Item 'HKCU:\Software\RegisteredApplications' -Force | Out-Null }
Set-ItemProperty -LiteralPath 'HKCU:\Software\RegisteredApplications' -Name 'SilDF' -Value 'Software\SilDF\Capabilities'

Add-Type -Namespace Win -Name Shell -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int id, int flags, IntPtr a, IntPtr b);'
[Win.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
'Added. Right-click a PDF file to see it.'
