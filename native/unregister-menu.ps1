# Removes what register-menu.ps1 added.
foreach ($key in 'HKCU:\Software\Classes\SystemFileAssociations\.pdf\shell\SilDF', 'HKCU:\Software\Classes\Applications\SilDF.exe') {
    if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Recurse -Force }
}
foreach ($key in 'HKCU:\Software\Classes\SilDF.pdf', 'HKCU:\Software\SilDF') {
    if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Recurse -Force }
}
Remove-ItemProperty -LiteralPath 'HKCU:\Software\Classes\.pdf\OpenWithProgids' -Name 'SilDF.pdf' -ErrorAction SilentlyContinue
Remove-ItemProperty -LiteralPath 'HKCU:\Software\RegisteredApplications' -Name 'SilDF' -ErrorAction SilentlyContinue
'Removed.'
