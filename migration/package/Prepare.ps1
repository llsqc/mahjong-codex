#requires -Version 5.1
Import-Module "$PSHOME\Modules\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psd1"
# Keep ASCII for Windows PowerShell 5.1. No persistent policy or PATH changes.
$ErrorActionPreference = 'Stop'
if (![Environment]::Is64BitProcess -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') {
    throw 'Run from a Windows x64 terminal'
}
$root = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
Set-Location -LiteralPath $root
$env:POWERSHELL_TELEMETRY_OPTOUT = '1'
$env:POWERSHELL_UPDATECHECK = 'Off'
$work = $null
$pwsh = (Get-Command pwsh.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if ($pwsh) {
    & $pwsh -NoProfile -NonInteractive -Command 'if ($PSVersionTable.PSVersion -lt [version]''7.2'' -or ![Environment]::Is64BitProcess) {exit 1}'
    if ($LASTEXITCODE) { $pwsh = $null }
}
if (!$pwsh) {
    $cache = Join-Path $root '.build-cache'
    foreach ($folder in $cache,"$cache\tools") {
        if ([IO.Directory]::CreateDirectory($folder).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
            throw "Expected local directory: $folder"
        }
    }
    $id = 'ps-' + [guid]::NewGuid().ToString('N').Substring(0,10)
    $work = Join-Path $cache $id
    New-Item -Path $work -ItemType Directory | Out-Null
    $zip = "$cache\tools\pwsh.zip"
    $hash = '8F4C3878C8DA9A5A599C23294FD585AB3C4269A4EC140CF18B7904CDCA132A48'
    if (!(Test-Path -LiteralPath $zip)) {
        $temp = "$work\download"
        if ($env:MAHJONG_OFFLINE) {
            [IO.File]::Copy((Join-Path $env:MAHJONG_OFFLINE 'tools\pwsh.zip'),$temp)
        } else {
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            $ProgressPreference = 'SilentlyContinue'
            Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/PowerShell/PowerShell/releases/download/v7.7.1/PowerShell-7.7.1-win-x64.zip' -OutFile $temp
        }
        if ((Get-FileHash -LiteralPath $temp).Hash -ne $hash) { throw 'SHA256 mismatch: tools/pwsh.zip' }
        [IO.File]::Move($temp,$zip)
    }
    if ((Get-FileHash -LiteralPath $zip).Hash -ne $hash) { throw "SHA256 mismatch: $zip" }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$work)
    $pwsh = "$work\pwsh.exe"
}
& $pwsh -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PSScriptRoot\Bootstrap.ps1"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
if ($work -and [IO.Path]::GetFullPath($work) -eq "$root\.build-cache\$id" -and $id -match '^ps-[a-f0-9]{10}$') {
    try { [IO.Directory]::Delete($work,$true) } catch { throw "Could not release temporary directory: $work" }
}
