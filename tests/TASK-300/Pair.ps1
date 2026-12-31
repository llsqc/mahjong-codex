#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Prototype,
    [Parameter(Mandatory)][string]$Candidate,
    [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = [IO.Path]::GetFullPath("$PSScriptRoot/../..")
$scratch = [IO.Path]::Combine($root, 'scratch')

function Resolve-EvidencePath([string]$Path) {
    $file = [IO.Path]::GetFullPath($Path, $root)
    if (![IO.Path]::GetExtension($file).Equals('.png', [StringComparison]::OrdinalIgnoreCase) -or
        !$file.StartsWith("$scratch\", [StringComparison]::Ordinal) -or
        $file.Substring($scratch.Length).Contains(':')) {
        throw "Expected a PNG under this worktree's scratch directory"
    }
    $dir = [IO.DirectoryInfo]::new([IO.Path]::GetDirectoryName($file))
    while ($dir.FullName -cne $root) {
        if (!$dir.Exists -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Expected existing directories without links'
        }
        $dir = $dir.Parent
    }
    if ([IO.FileInfo]::new($file).LinkTarget) { throw 'File links are not allowed' }
    return $file
}

$left = Resolve-EvidencePath $Prototype
$right = Resolve-EvidencePath $Candidate
$target = Resolve-EvidencePath $OutputPath
if ($target -in $left,$right -or [IO.File]::Exists($target)) { throw 'Output already exists' }

$a = $b = $pair = $graphics = $stream = $null
try {
    $a = [Drawing.Bitmap]::new($left)
    $b = [Drawing.Bitmap]::new($right)
    if ($a.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid -or
        $b.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid) { throw 'PNG data required' }
    if ($a.Size -ne $b.Size) { throw "Size mismatch: $($a.Size) / $($b.Size)" }
    $pair = [Drawing.Bitmap]::new(2 * $a.Width, $a.Height)
    $graphics = [Drawing.Graphics]::FromImage($pair)
    $graphics.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
    $src = [Drawing.Rectangle]::new(0, 0, $a.Width, $a.Height)
    $dst = [Drawing.Rectangle]::new($a.Width, 0, $a.Width, $a.Height)
    $graphics.DrawImage($a, $src, $src, [Drawing.GraphicsUnit]::Pixel)
    $graphics.DrawImage($b, $dst, $src, [Drawing.GraphicsUnit]::Pixel)
    $stream = [IO.File]::Open($target, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    $pair.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    Write-Output "$target ($($pair.Width)x$($pair.Height))"
} finally {
    foreach ($item in $stream,$graphics,$pair,$b,$a) {
        if ($null -ne $item) { $item.Dispose() }
    }
}
