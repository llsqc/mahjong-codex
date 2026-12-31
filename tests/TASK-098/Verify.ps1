#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Zip,[Parameter(Mandatory)][string]$OldZip,[switch]$Run)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$Zip = (Resolve-Path -LiteralPath $Zip).Path
$OldZip = (Resolve-Path -LiteralPath $OldZip).Path
$name = [IO.Path]::GetFileNameWithoutExtension($Zip)
$folder = Join-Path $root ("scratch/便携 复验 " + [guid]::NewGuid().ToString('N').Substring(0,8))
function Assert-Hash([string]$Path,[string]$Digest) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Digest) { throw "Mismatch $Path" }
}
function Assert-Tree([string]$Directory,[string]$Manifest,[int]$Count) {
    $rows = @(Get-Content -LiteralPath $Manifest)
    $files = @(Get-ChildItem -LiteralPath $Directory -Recurse -Force -File)
    if ($files.Count -ne $Count -or $rows.Count -ne ($Count - [int]($Count -eq 524))) { throw "Inventory $Directory" }
    $expected = @{}
    foreach ($line in $rows) {
        $hash,$rel = $line -split '  ',2
        $rel = $rel.Replace('\','/')
        if ($rel.Contains('..') -or $rel -notmatch '^[a-zA-Z0-9_.-]+(/[a-zA-Z0-9_.-]+)*$') { throw "Path $rel" }
        $expected.Add($rel,$hash)
        Assert-Hash (Join-Path $Directory $rel) $hash
    }
    foreach ($file in $files) {
        $key = [IO.Path]::GetRelativePath($Directory,$file.FullName).Replace('\','/')
        if (!$expected.ContainsKey($key) -and $file.FullName -ne $Manifest) { throw "Unlisted file $key" }
    }
}
Assert-Hash $Zip ((Get-Content -LiteralPath "$Zip.sha256" -Raw) -split '  ',2)[0]
Assert-Hash $OldZip '5E9E1E2664625B3F9D95F31C3A2FB32314FFD48FC13C42FE0D437245D40C72AA'
if (Test-Path -LiteralPath $folder) { throw 'Use a fresh folder' }
[IO.Compression.ZipFile]::ExtractToDirectory($Zip,"$folder/新版")
[IO.Compression.ZipFile]::ExtractToDirectory($OldZip,"$folder/原版")
$dir = (Resolve-Path -LiteralPath "$folder/新版/$name").Path
$old = (Resolve-Path -LiteralPath "$folder/原版/MahjongCodex-V31-win-x64-217rc3").Path
$runtime = Join-Path $dir 'runtime'
$manifest = Join-Path $dir 'SHA256SUMS.txt'
$known = "$root/migration/package"
Assert-Tree $dir $manifest 524
. "$known/CheckBinaries.ps1"
Assert-PortableBinaries $dir $root
Assert-Tree $runtime "$known/runtime-10.0.16.sha256" 479
Assert-Tree $old "$known/RC3.sha256" 39
foreach ($f in 'Rollback.ps1','runtime-10.0.16.sha256','RC3.sha256','README.txt','NOTICE.txt') {
    Assert-Hash "$dir/$f" (Get-FileHash -LiteralPath "$known/$f").Hash
}
foreach ($i in 1..20) {
    $f = 'demo-v1/demo-{0:D2}.json' -f $i
    Assert-Hash "$dir/$f" (Get-FileHash -LiteralPath "$old/$f").Hash
}
"Verified 524 files, 479 runtime and notices, 39 RC3, 20 identical records"
"Extracted: $dir"
if (!$Run) { return }
function Get-OriginalSettingsDigest {
    $file = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MahjongCodex/settings.json'
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { return 'absent' }
    return (Get-FileHash -LiteralPath $file).Hash
}
function Start-IsolatedDemo([string]$AppDir) {
    $info = [Diagnostics.ProcessStartInfo]::new((Join-Path $AppDir 'MahjongCodex.App.exe'))
    $info.UseShellExecute = $false
    $info.WorkingDirectory = $folder
    $info.Environment['PATH'] = "$env:SystemRoot\System32"
    $info.Environment['DOTNET_ROOT'] = "$folder/不存在"
    $info.Environment['DOTNET_ROOT_X64'] = "$folder/不存在"
    $info.Environment['DOTNET_MULTILEVEL_LOOKUP'] = '0'
    [Diagnostics.Process]::Start($info)
}
function Test-StartedDemo([Diagnostics.Process]$Process,[string]$AppDir) {
    $until = [DateTime]::UtcNow.AddSeconds(70)
    try {
        do {
            Start-Sleep -Milliseconds 300
            $Process.Refresh()
            if ($Process.HasExited) { throw "Exit $($Process.ExitCode)" }
        } until ($Process.MainWindowTitle -eq 'Mahjong Codex' -or [DateTime]::UtcNow -gt $until)
        if ($Process.MainWindowTitle -ne 'Mahjong Codex' -or $Process.Path -ne (Join-Path $AppDir 'MahjongCodex.App.exe')) { throw 'Unexpected window' }
        Start-Sleep -Milliseconds 1200
        $Process.Refresh()
        $mods = @($Process.Modules)
        $expected = @{
            'hostfxr.dll' = 'host/fxr/10.0.16'
            'hostpolicy.dll' = 'shared/Microsoft.NETCore.App/10.0.16'
            'coreclr.dll' = 'shared/Microsoft.NETCore.App/10.0.16'
            'wpfgfx_cor3.dll' = 'shared/Microsoft.WindowsDesktop.App/10.0.16'
        }
        foreach ($entry in $expected.GetEnumerator()) {
            $module = @($mods | Where-Object ModuleName -eq $entry.Key)
            $absolute = [IO.Path]::GetFullPath("$runtime/$($entry.Value)/$($entry.Key)")
            if ($module.Count -ne 1 -or $module[0].FileName -ne $absolute) { throw "Expected $absolute, got $($module.FileName)" }
            "$($Process.Id) $($module[0].FileName)"
        }
        if ($mods | Where-Object { $_.FileName -match '\\Program Files( \(x86\))?\\dotnet\\|\\python[0-9]*\.dll$' }) { throw 'External modules' }
    } finally {
        if (!$Process.HasExited -and $Process.Path -eq (Join-Path $AppDir 'MahjongCodex.App.exe')) {
            if (!$Process.CloseMainWindow() -or !$Process.WaitForExit(15000)) { throw "Exit manually: $($Process.Id)" }
        }
    }
    if ($Process.ExitCode -ne 0) { throw "Exit $($Process.ExitCode)" }
    "$($Process.Id) exited normally"
}
$original = Get-OriginalSettingsDigest
$priorRoot = $env:DOTNET_ROOT_X64
$config = Join-Path $dir 'config/demo.json'
Test-StartedDemo (Start-IsolatedDemo $dir) $dir
$pref = Get-Content -LiteralPath $config -Raw | ConvertFrom-Json
if ($pref.PlayStyle -ne 'balanced') { throw 'No initial preferences' }
$pref.PlayStyle = 'safe'
$pref.Opacity = .75
$pref | ConvertTo-Json | Set-Content -LiteralPath "$folder/配置副本.json" -Encoding utf8NoBOM
Copy-Item -LiteralPath "$folder/配置副本.json" -Destination $config -Force
$copied = (Get-FileHash -LiteralPath $config).Hash
Test-StartedDemo (Start-IsolatedDemo $dir) $dir
Assert-Hash $config $copied
$oldProcess = & "$dir/Rollback.ps1" -Previous $old
Test-StartedDemo $oldProcess $old
Assert-Tree $old "$known/RC3.sha256" 39
Assert-Hash $config $copied
Assert-Hash "$folder/配置副本.json" $copied
if ($priorRoot -ne $env:DOTNET_ROOT_X64 -or (Get-OriginalSettingsDigest) -ne $original) { throw 'Original settings or parent changed' }
"PASS: config copy preserved, original profile unchanged, rollback verified"
