#requires -Version 7.2
$ErrorActionPreference = 'Stop'
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64') {
    throw 'Windows x64 and PowerShell x64 required'
}
$root = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
Set-Location -LiteralPath $root
$inputs = @('LICENSE','NOTICE','THIRD_PARTY_NOTICES.md','PRIVACY.md','RELEASE.md',
            'dotnet','tools/Practice','migration/package','src','scripts/export_demo_v1.py',
            'tests/TASK-115','tests/TASK-117/matches','tests/TASK-119','tests/TASK-120',
            'reports/TASK-121/demo-v1-hashes.json')
$commit = git rev-parse --verify HEAD
if ($LASTEXITCODE) { throw 'Use a Git clone with a valid HEAD' }
git diff --quiet $commit -- @inputs
if ($LASTEXITCODE) { throw 'Commit tracked build inputs first. Only HEAD is packaged.' }
"Building $commit"
$cache = "$root/.build-cache"
$dist = "$root/dist"
foreach ($folder in $cache,"$cache/tools","$cache/feed",$dist) {
    if ([IO.Directory]::CreateDirectory($folder).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {
        throw "Expected local directory: $folder"
    }
}
$id = [guid]::NewGuid().ToString('N').Substring(0,10)
$job = "$cache/$id"
. "$PSScriptRoot/UnifiedVersion.ps1"
$suffix = "$(Get-Date -Format yyyyMMdd-HHmmss)-$id"
$name = "$packagePrefix$suffix"
$stage = "$job/src"
New-Item -ItemType Directory -Path $job | Out-Null
[void][IO.Directory]::CreateDirectory("$job/feed")
$deps = Get-Content -LiteralPath "$PSScriptRoot/dependencies.json" -Raw | ConvertFrom-Json
foreach ($dep in $deps) {
    $path = "$cache/$($dep.path)"
    if (!(Test-Path -LiteralPath $path)) {
        $temp = "$job/download"
        if ($env:MAHJONG_OFFLINE) {
            [IO.File]::Copy((Join-Path $env:MAHJONG_OFFLINE $dep.path),$temp)
        } else {
            "Downloading $($dep.url)"
            Invoke-WebRequest -Uri $dep.url -OutFile $temp -MaximumRedirection 0
        }
        if ((Get-FileHash -LiteralPath $temp).Hash -ne $dep.sha256) { throw "SHA256 mismatch: $($dep.path)" }
        [IO.File]::Move($temp,$path)
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $dep.sha256) { throw "SHA256 mismatch: $path" }
    if ($dep.path.StartsWith('feed/')) { [IO.File]::Copy($path,"$job/$($dep.path)") }
}
# Never execute a previously extracted tool, or restore from a shared package folder.
git archive --format=zip "--output=$job/source.zip" $commit -- @inputs
if ($LASTEXITCODE) { throw 'Git export failed' }
[IO.Compression.ZipFile]::ExtractToDirectory("$job/source.zip",$stage)
[IO.Compression.ZipFile]::ExtractToDirectory("$cache/tools/sdk.zip","$job/sdk")
[IO.Compression.ZipFile]::ExtractToDirectory("$cache/tools/python.zip","$job/python")
$env:DOTNET_ROOT = "$job/sdk"
$env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:LOCALAPPDATA = [IO.Directory]::CreateDirectory("$job/local").FullName
$env:APPDATA = [IO.Directory]::CreateDirectory("$job/roaming").FullName
$env:DOTNET_CLI_HOME = "$stage/scratch/sdk"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:UseSharedCompilation = 'false'
$env:NUGET_HTTP_CACHE_PATH = "$job/http"
$env:NUGET_PLUGINS_CACHE_PATH = "$job/plugins"
$env:NUGET_CERT_REVOCATION_MODE = 'offline'
$env:TEMP = $env:TMP = [IO.Directory]::CreateDirectory("$job/temp").FullName
Set-Location -LiteralPath "$stage/dotnet"
if ((& "$job/sdk/dotnet.exe" --version) -ne '10.0.405' -or $LASTEXITCODE) { throw 'Expected SDK 10.0.405' }
& "$job/python/python.exe" -B "$stage/scripts/export_demo_v1.py"
if ($LASTEXITCODE) { throw 'Demo export failed' }
& "$stage/migration/package/Build.ps1" -Task228 -Unified -Name $suffix -SourceCommit $commit -Feed "$job/feed" -DotNetHome "$job/sdk"
[IO.Directory]::Move("$stage/scratch/$name","$dist/$name")
foreach ($suffix in '.zip','.zip.sha256') { [IO.File]::Move("$stage/scratch/$name$suffix","$dist/$name$suffix") }
"Verified: $dist/$name/MahjongCodex.exe"
"ZIP: $dist/$name.zip"
Set-Location -LiteralPath $root
$full = [IO.Path]::GetFullPath($job)
if ($full -eq "$root\.build-cache\$id" -and $id -match '^[a-f0-9]{10}$') {
    try { [IO.Directory]::Delete($full,$true) } catch { throw "Could not release temporary directory: $full" }
}
