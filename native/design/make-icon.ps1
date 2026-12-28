# Writes ..\app.ico from Brand.Draw in the built program (run build.bat first, then again after).
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
$root = Split-Path $PSScriptRoot
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\bin\SilDF.exe"))
$draw = $assembly.GetType('Brand').GetMethod('Image')
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pictures = foreach ($size in $sizes) {
    $image = $draw.Invoke($null, @([int]$size))
    $memory = New-Object IO.MemoryStream
    $image.Save($memory, [Drawing.Imaging.ImageFormat]::Png)
    , $memory.ToArray()
}
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $w.Write([byte]($sizes[$i] % 256)); $w.Write([byte]($sizes[$i] % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pictures[$i].Length); $w.Write([uint32]$offset)
    $offset += $pictures[$i].Length
}
foreach ($picture in $pictures) { $w.Write($picture) }
[IO.File]::WriteAllBytes("$root\app.ico", $out.ToArray())
"Wrote $root\app.ico"
