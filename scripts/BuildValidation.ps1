#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Name,
      [Parameter(Mandatory)][string]$Feed,
      [string]$DotNetHome = "$env:ProgramFiles\dotnet")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$scratch = Join-Path $root 'scratch'
$out = Join-Path $scratch $Name
$zip = "$out.zip"
if ((Test-Path -LiteralPath $out) -or (Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath "$zip.sha256")) { throw 'Choose a fresh output name' }
if ($Feed -notmatch '^[a-zA-Z]:[\\/]' -or !(Test-Path -LiteralPath $Feed -PathType Container)) { throw 'Local package folder required' }
$env:DOTNET_CLI_HOME = "$scratch/sdk"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
$env:NUGET_PACKAGES = "$scratch/packages"
$env:DOTNET_NOLOGO = '1'
$source = (Resolve-Path -LiteralPath $DotNetHome).Path
$dotnet = Join-Path $source 'dotnet.exe'
# Isolate SDK artifacts from the developer builds.
$artifacts = Join-Path $scratch ('build-validation-' + [guid]::NewGuid().ToString('N'))
if (Test-Path -LiteralPath $artifacts) { throw 'Artifacts path must be new' }
$project = "$root/dotnet/src/ValidationCenter"
& $dotnet restore $project --artifacts-path $artifacts --source $Feed --locked-mode -p:NuGetAudit=false -v:q
if ($LASTEXITCODE) { throw 'Locked restore failed' }
& $dotnet build $project --artifacts-path $artifacts -c Release --no-restore -p:ValidationPortable=true -p:DebugType=None -p:DebugSymbols=false -v:q
if ($LASTEXITCODE) { throw 'Release build failed' }
Copy-Item -LiteralPath "$artifacts/bin/ValidationCenter/release" -Destination $out -Recurse
$modules = 'Desktop Domain GameState Replay Scoring Tiles Vision ValidationCenter'.Split(' ')
$allowed = @($modules | ForEach-Object { "MahjongCodex.$_.dll" }) + @(
    'MahjongCodex.ValidationCenter.exe','MahjongCodex.ValidationCenter.deps.json','MahjongCodex.ValidationCenter.runtimeconfig.json')
if (Compare-Object $allowed @(Get-ChildItem -LiteralPath $out -Force -Name)) { throw 'Unexpected app output' }
$pe = [IO.File]::ReadAllBytes("$out/MahjongCodex.ValidationCenter.exe")
if ([BitConverter]::ToUInt16($pe,[BitConverter]::ToInt32($pe,60)+4) -ne 0x8664) { throw 'Expected AMD64 apphost' }
function Copy-VerifiedFile([string]$From,[string]$To,[string]$Digest) {
    $file = Get-Item -LiteralPath $From -Force
    if ($file.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw "Unexpected link $From" }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($To))
    [IO.File]::Copy($file.FullName,$To,$false)
    if ((Get-FileHash -LiteralPath $To).Hash -ne $Digest) { throw "Unexpected hash $From" }
}
$runtime = Get-Content -LiteralPath "$root/migration/package/runtime-10.0.16.sha256"
if ($runtime.Count -ne 479) { throw 'Runtime inventory incomplete' }
foreach ($line in $runtime) {
    $digest,$rel = $line -split '  ',2
    if ($rel -notmatch '^(LICENSE\.txt|ThirdPartyNotices\.txt|host/fxr/10\.0\.16/hostfxr\.dll|shared/Microsoft\.(NETCore|WindowsDesktop)\.App/10\.0\.16/([a-zA-Z-]+/)?[A-Za-z0-9_.-]+)$' -or $rel.Contains('..')) { throw "Unexpected runtime item $rel" }
    Copy-VerifiedFile "$source/$rel" "$out/runtime/$rel" $digest
}
Copy-Item -LiteralPath "$root/docs/validation-center.md" -Destination "$out/README.md"
Copy-Item -LiteralPath "$root/docs/tile-labels.html" -Destination "$out/tile-labels.html"
$files = Get-ChildItem -LiteralPath $out -Force -File -Recurse | Sort-Object FullName
$files | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName).Hash,[IO.Path]::GetRelativePath($out,$_.FullName).Replace('\','/')
} | Set-Content -LiteralPath "$out/SHA256SUMS.txt" -Encoding ascii
[IO.Compression.ZipFile]::CreateFromDirectory($out,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
'{0}  {1}' -f (Get-FileHash -LiteralPath $zip).Hash,"$Name.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Get-Content -LiteralPath "$zip.sha256"
