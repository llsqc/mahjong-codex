#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$tool = "$PSScriptRoot/Pair.ps1"
$root = [IO.Path]::GetFullPath("$PSScriptRoot/../..")
$folder = "$root\scratch\TASK-300-$([guid]::NewGuid().ToString('N'))"
if ((Get-Item -LiteralPath "$root\scratch" -ErrorAction SilentlyContinue).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'Linked scratch directory'
}
[IO.Directory]::CreateDirectory($folder) | Out-Null
$a = "$folder\a.png"
$b = "$folder\b.png"
$short = "$folder\short.png"
$pair = "$folder\pair.png"
function New-Fixture([string]$Path, [int]$Height, [int]$Offset) {
    $img = [Drawing.Bitmap]::new(4,$Height)
    try {
        $img.SetResolution(96 + $Offset, 96 + $Offset)
        for ($y=0; $y -lt $Height; $y++) {
            for ($x=0; $x -lt 4; $x++) {
                $img.SetPixel($x,$y,[Drawing.Color]::FromArgb($Offset,$x,$y))
            }
        }
        $img.Save($Path,[Drawing.Imaging.ImageFormat]::Png)
    } finally { $img.Dispose() }
}
function Assert-Rejected([string]$Right, [string]$Target, [string]$Reason) {
    try { & $tool $a $Right $Target }
    catch {
        if ($_.Exception.Message.StartsWith($Reason)) { return }
        throw
    }
    throw "Expected rejection: $Reason"
}
New-Fixture $a 3 0
New-Fixture $b 3 24
New-Fixture $short 2 0
$before = (Get-FileHash -LiteralPath $a,$b).Hash -join ''
& $tool $a $b $pair
$img = [Drawing.Bitmap]::new($pair)
try {
    if ($img.Width -ne 8 -or $img.Height -ne 3) { throw 'Bad dimensions' }
    for ($y=0; $y -lt 3; $y++) {
        for ($x=0; $x -lt 8; $x++) {
            $expected = [Drawing.Color]::FromArgb(24 * [int]($x -ge 4), $x % 4, $y)
            if ($img.GetPixel($x,$y).ToArgb() -ne $expected.ToArgb()) { throw "Bad pixel $x,$y" }
        }
    }
} finally { $img.Dispose() }
Assert-Rejected $short "$folder\bad.png" 'Size mismatch'
if (Test-Path "$folder\bad.png") { throw 'Mismatched pair written' }
Assert-Rejected $b "$folder\.\a.png" 'Output already exists'
Assert-Rejected $b $b 'Output already exists'
Assert-Rejected $b $pair 'Output already exists'
Assert-Rejected "$root\scratch\..\outside.png" "$folder\bad.png" 'Expected a PNG'
if (((Get-FileHash -LiteralPath $a,$b).Hash -join '') -ne $before) { throw 'Inputs changed' }
'PASS dimensions, 24 pixels, 5 rejection cases, unchanged inputs'
