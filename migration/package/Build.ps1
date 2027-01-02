#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Name,
      [Parameter(Mandatory)][string]$Feed,
      [switch]$Task228,
      [switch]$History,
      [switch]$Practice,
      [switch]$Unified,
      [ValidatePattern('^[0-9a-f]{40}$')][string]$SourceCommit,
      [string]$DotNetHome = "$env:ProgramFiles\dotnet")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$scratch = Join-Path $root 'scratch'
$outputName = $Name
$versionArgs = @()
if ($Unified) {
    if ($Practice -or $History -or !$Task228) { throw 'Unified requires Task228 only' }
    . "$PSScriptRoot/UnifiedVersion.ps1"
    if (!$SourceCommit) { $SourceCommit = Get-UnifiedCommit $root }
    $outputName = "$packagePrefix$Name"
    $versionArgs = @("-p:FileVersion=$fileVersion","-p:Company=$publisher","-p:Authors=$publisher",
        "-p:Copyright=$copyright","-p:Product=MahjongCodex Lite",
        "-p:InformationalVersion=v$release+$SourceCommit","-p:SourceRevisionId=$SourceCommit",
        "-p:IncludeSourceRevisionInInformationalVersion=false","-p:PublishRepositoryUrl=false",
        "-p:EnableSourceControlManagerQueries=false","-p:RepositoryUrl=")
}
$out = Join-Path $scratch $outputName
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
if ($Unified) {
    $hostTemplate = "$source/packs/Microsoft.NETCore.App.Host.win-x64/10.0.16/runtimes/win-x64/native/apphost.exe"
    if ((Get-FileHash -LiteralPath $hostTemplate).Hash -ne 'AE8F9F4DEAF8CCBCAC32D7513062D3847D14A7B46CBD883BD2EDD6AFA5D49796') {
        throw 'Unexpected Lite apphost template'
    }
}
# Never reuse the normal build/test obj, including SDK apphost intermediate files.
$artifacts = Join-Path $scratch ('build098-' + [guid]::NewGuid().ToString('N'))
if (Test-Path -LiteralPath $artifacts) { throw 'Artifacts path must be new' }
if ($Practice) { $History = $true }
if ($History -and !$Task228) { throw "History needs Task228" }
if ($Task228) {
    # Restore the test graph once. Keep generated files separate even after local tests.
    $previousArtifacts = $env:ArtifactsPath
    Push-Location $root
    try {
        $env:ArtifactsPath = $artifacts
        & $dotnet restore dotnet/tests/App.Tests/App.Tests.csproj --locked-mode --source $Feed -p:NuGetAudit=false
        if ($LASTEXITCODE) { throw 'Locked test graph restore failed' }
        & $dotnet build dotnet/src/App @versionArgs -c Release --no-restore --artifacts-path $artifacts -p:DebugType=None -p:DebugSymbols=false -p:PlatformTarget=x64 -p:UseAppHost=true "-p:AkagiLogClient=$($Unified.IsPresent)" "-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/Task228.targets" -v:q
        if ($LASTEXITCODE) { throw 'Portable build failed' }
        Copy-Item -LiteralPath "$artifacts/bin/App/release" -Destination $out -Recurse
    } finally {
        $env:ArtifactsPath = $previousArtifacts
        Pop-Location
    }
} else {
    Push-Location "$root/dotnet"
    try {
        & $dotnet restore src/App --artifacts-path $artifacts --source $Feed --locked-mode -p:NuGetAudit=false -v:q
        if ($LASTEXITCODE) { throw 'Locked restore failed' }
        & $dotnet publish src/App --artifacts-path $artifacts -c Release --no-restore --no-self-contained -p:DebugType=None -p:DebugSymbols=false -p:PlatformTarget=x64 -p:UseAppHost=true "-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/Portable.targets" -o $out -v:q
        if ($LASTEXITCODE) { throw 'Release build failed' }
    } finally { Pop-Location }
}
$modules = 'Akagi App Codex Decision Desktop Domain GameState Replay Scoring Strategy Tiles Vision WebFlow WebMatch WebStream'.Split(' ')
$allowed = @($modules | ForEach-Object { "MahjongCodex.$_.dll" }) + @('MahjongCodex.App.exe','MahjongCodex.App.deps.json','MahjongCodex.App.runtimeconfig.json')
if (Compare-Object $allowed @(Get-ChildItem -LiteralPath $out -Force -Name)) { throw 'Unexpected app output' }
. "$PSScriptRoot/CheckBinaries.ps1"
Assert-PortableBinaries $out $root -Lite:$Unified
$deps = Get-Content -LiteralPath "$out/MahjongCodex.App.deps.json" -Raw | ConvertFrom-Json -AsHashtable
# Keep locked internal project references independent of the public PE version.
foreach ($item in $deps.libraries.GetEnumerator()) {
    $depVersion = if (!$Unified) { '[0-9.]+' } elseif ($item.Value.type -eq 'project') {
        [regex]::Escape("1.0.0")
    } else { [regex]::Escape("1.0.0.0") }
    if ($item.Value.type -notin 'project','reference' -or $item.Key -notmatch ('^MahjongCodex\.([A-Za-z]+)(\.Reference)?/' + $depVersion + '$') -or $Matches[1] -notin $modules) { throw "Unexpected dependency $($item.Key)" }
}
$pe = [IO.File]::ReadAllBytes("$out/MahjongCodex.App.exe")
if ([BitConverter]::ToUInt16($pe,[BitConverter]::ToInt32($pe,60)+4) -ne 0x8664) { throw 'Expected AMD64 apphost' }
function Copy-VerifiedFile([string]$From,[string]$To,[string]$Digest) {
    $file = Get-Item -LiteralPath $From -Force
    if ($file.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw "Unexpected link $From" }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($To))
    [IO.File]::Copy($file.FullName,$To,$false)
    if ((Get-FileHash -LiteralPath $To).Hash -ne $Digest) { throw "Unexpected hash $From" }
}
if (!$Unified) {
    $runtime = Get-Content -LiteralPath "$PSScriptRoot/runtime-10.0.16.sha256"
    if ($runtime.Count -ne 479) { throw 'Runtime inventory incomplete' }
    foreach ($line in $runtime) {
        $digest,$rel = $line -split '  ',2
        if ($rel -notmatch '^(LICENSE\.txt|ThirdPartyNotices\.txt|host/fxr/10\.0\.16/hostfxr\.dll|shared/Microsoft\.(NETCore|WindowsDesktop)\.App/10\.0\.16/([a-zA-Z-]+/)?[A-Za-z0-9_.-]+)$' -or $rel.Contains('..')) { throw "Unexpected runtime item $rel" }
        Copy-VerifiedFile "$source/$rel" "$out/runtime/$rel" $digest
    }
}
$manifest = Get-Content -LiteralPath "$root/dotnet/src/App/DemoLibrary/Manifest.cs" -Raw
$hashes = [regex]::Matches($manifest,'"[0-9A-F]{64}"')
if ($hashes.Count -ne 20) { throw 'Unexpected demo manifest' }
foreach ($i in 1..20) {
    $file = 'demo-{0:D2}.json' -f $i
    Copy-VerifiedFile "$scratch/demo-v1/$file" "$out/demo-v1/$file" $hashes[$i-1].Value.Trim('"')
}
if ($Unified) {
    . "$PSScriptRoot/UnifiedManifest.ps1"
    Copy-VerifiedFile "$source/ThirdPartyNotices.txt" "$out/ThirdPartyNotices.txt" $noticeHash
    foreach ($doc in $documents.GetEnumerator()) {
        Copy-Item -LiteralPath $doc.Value -Destination "$out/$($doc.Key)"
    }
} else {
    foreach ($doc in 'README.txt','NOTICE.txt','Rollback.ps1','RC3.sha256','runtime-10.0.16.sha256') {
        Copy-Item -LiteralPath "$PSScriptRoot/$doc" -Destination $out
    }
}
[IO.File]::WriteAllText("$out/portable.flag","offline-demo-v1")
function Add-OfflineTool([string]$Tool) {
    $project = "$root/tools/$Tool/$Tool.csproj"
    & $dotnet restore $project --artifacts-path $artifacts --source $Feed --locked-mode -p:NuGetAudit=false -v:q
    if ($LASTEXITCODE) { throw "$Tool restore failed" }
    & $dotnet publish $project --artifacts-path $artifacts --no-restore -c Release --no-self-contained "-p:CandidateDir=$out" -p:DebugType=None -p:DebugSymbols=false -p:PlatformTarget=x64 -o "$artifacts/$Tool" -v:q
    if ($LASTEXITCODE) { throw "$Tool publish failed" }
    foreach ($suffix in 'exe','dll','deps.json','runtimeconfig.json') {
        Copy-Item -LiteralPath "$artifacts/$Tool/MahjongCodex.$Tool.$suffix" -Destination $out
    }
    Copy-Item -LiteralPath "$root/docs/$($Tool.ToLowerInvariant()).md" -Destination $out
}
if ($History) {
    Add-OfflineTool History
    if ($Practice) { Add-OfflineTool Practice }
    Assert-PortableBinaries $out $root -WithHistory -WithPractice:$Practice
}
if ($Unified) {
    Rename-Item -LiteralPath "$out/MahjongCodex.App.exe" -NewName 'MahjongCodex.exe'
    if (@(Get-ChildItem -LiteralPath $out -File -Filter '*.exe').Count -ne 1) { throw 'Expected one user entry' }
}
$files = Get-ChildItem -LiteralPath $out -Force -File -Recurse | Sort-Object FullName
$files | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName).Hash,[IO.Path]::GetRelativePath($out,$_.FullName).Replace('\','/')
} | Set-Content -LiteralPath "$out/SHA256SUMS.txt" -Encoding ascii
[IO.Compression.ZipFile]::CreateFromDirectory($out,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
'{0}  {1}' -f (Get-FileHash -LiteralPath $zip).Hash,"$outputName.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
if ($Unified) {
    & "$PSScriptRoot/Verify.ps1" -Folder $out -Extract "$artifacts/check" -AppSource "$artifacts/bin/App/release" -SourceCommit $SourceCommit
}
Get-Content -LiteralPath "$zip.sha256"
