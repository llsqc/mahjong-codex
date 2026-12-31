#requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Previous)
$ErrorActionPreference = 'Stop'
$previousPath = (Resolve-Path -LiteralPath $Previous).Path
$runtime = (Resolve-Path -LiteralPath "$PSScriptRoot/runtime").Path
$candidate = Join-Path $PSScriptRoot 'MahjongCodex.App.exe'
if (Get-Process -Name MahjongCodex.App -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $candidate }) {
    throw 'Exit the portable candidate before rollback.'
}
function Assert-Inventory([string]$Folder, [string]$Manifest, [int]$Count) {
    $items = @(Get-ChildItem -LiteralPath $Folder -Force -Recurse)
    if ($items | Where-Object { $_.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) }) { throw 'Unexpected links' }
    $files = @($items | Where-Object { !$_.PSIsContainer })
    $rows = @(Get-Content -LiteralPath $Manifest)
    if ($files.Count -ne $Count -or $rows.Count -ne $Count) { throw "Unexpected file count in $Folder" }
    foreach ($row in $rows) {
        $digest,$relative = $row -split '  ',2
        if ($relative -notmatch '^[A-Za-z0-9_.-]+([/\\][A-Za-z0-9_.-]+)*$' -or $relative.Contains('..')) { throw 'Invalid path' }
        $path = Join-Path $Folder $relative
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $digest) { throw "Hash mismatch: $relative" }
    }
}
Assert-Inventory $previousPath "$PSScriptRoot/RC3.sha256" 39
Assert-Inventory $runtime "$PSScriptRoot/runtime-10.0.16.sha256" 479
$info = New-Object System.Diagnostics.ProcessStartInfo
$info.FileName = Join-Path $previousPath 'MahjongCodex.App.exe'
$info.WorkingDirectory = $previousPath
$info.UseShellExecute = $false
$info.EnvironmentVariables['DOTNET_ROOT_X64'] = $runtime
$info.EnvironmentVariables['DOTNET_ROOT'] = $runtime
$info.EnvironmentVariables['DOTNET_MULTILEVEL_LOOKUP'] = '0'
[Diagnostics.Process]::Start($info)
