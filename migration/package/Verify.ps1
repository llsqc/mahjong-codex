#requires -Version 7.2
param([Parameter(Mandatory)][string]$Folder,[Parameter(Mandatory)][string]$Extract,
      [ValidatePattern('^[0-9a-f]{40}$')][string]$SourceCommit,
      [string]$AppSource,[ValidatePattern('^[0-9a-fA-F]{64}$')][string]$TrustedZipHash)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/UnifiedManifest.ps1"
. "$PSScriptRoot/UnifiedVersion.ps1"
if (!$SourceCommit) { $SourceCommit = Get-UnifiedCommit $repo }
$Folder = (Resolve-Path -LiteralPath $Folder).Path
$Extract = [IO.Path]::GetFullPath($Extract,$PWD.Path)
$name = Split-Path -Leaf $Folder
$zipHash = (Get-FileHash -LiteralPath "$Folder.zip").Hash
if (($TrustedZipHash -and $TrustedZipHash -ne $zipHash) -or
    (Get-Content -Raw -LiteralPath "$Folder.zip.sha256").Trim() -cne "$zipHash  $name.zip") {
    throw 'ZIP SHA256 mismatch'
}
if (Test-Path -LiteralPath $Extract) { throw 'Use a fresh extraction directory' }
$expected = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
foreach ($doc in $documents.GetEnumerator()) {
    $expected.Add($doc.Key,(Get-FileHash -LiteralPath $doc.Value).Hash)
}
if ($expected['LICENSE'] -ne 'CFC7749B96F63BD31C3C42B5C471BF756814053E847C10F3EB003417BC523D30') {
    throw 'Unexpected Apache-2.0 text'
}
$expected.Add('portable.flag',[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
    [Text.Encoding]::ASCII.GetBytes('offline-demo-v1'))))
$expected.Add('ThirdPartyNotices.txt',$noticeHash)
. "$PSScriptRoot/CheckBinaries.ps1"
$demos = Get-Content -Raw -LiteralPath "$repo/reports/TASK-121/demo-v1-hashes.json" | ConvertFrom-Json -AsHashtable
if ($demos.Count -ne 20) { throw 'Demo inventory' }
foreach ($demo in $demos.GetEnumerator()) { $expected.Add("demo-v1/$($demo.Key)",$demo.Value.ToUpperInvariant()) }
$modules = 'Akagi App Codex Decision Desktop Domain GameState Replay Scoring Strategy Tiles Vision WebFlow WebMatch WebStream'.Split(' ')
$apps = @($modules | ForEach-Object { "MahjongCodex.$_.dll" }) + @(
    'MahjongCodex.App.exe','MahjongCodex.App.deps.json','MahjongCodex.App.runtimeconfig.json')
foreach ($app in $apps) {
    $rel = if ($app -eq 'MahjongCodex.App.exe') { 'MahjongCodex.exe' } else { $app }
    # At build time compare to the compiler output before renaming. Later use a trusted ZIP digest.
    $source = if ($AppSource) { "$AppSource/$app" } else { "$Folder/$rel" }
    if ($rel -match '\.(dll|exe)$') {
        $info = [Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path -LiteralPath $source).Path)
        if ($rel -eq 'MahjongCodex.exe') {
            Assert-LiteHost ([IO.File]::ReadAllBytes($info.FileName))
        } elseif ([Reflection.AssemblyName]::GetAssemblyName($info.FileName).Name -cne [IO.Path]::GetFileNameWithoutExtension($rel)) {
            throw "Unified assembly mismatch: $rel"
        }
        if ($info.CompanyName -cne $publisher -or $info.LegalCopyright -cne $copyright -or
            $info.ProductName -cne 'MahjongCodex Lite') { throw "Lite attribution mismatch: $rel" }
        $numeric = "$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart).$($info.FilePrivatePart)"
        if ($info.ProductVersion -cne "v$release+$SourceCommit" -or
            $info.FileVersion -cne $fileVersion -or $numeric -cne $fileVersion) {
            throw "Unified version mismatch: $rel"
        }
    }
    if ($rel -eq 'MahjongCodex.App.runtimeconfig.json') {
        $config = (Get-Content -Raw -LiteralPath $source | ConvertFrom-Json -AsHashtable).runtimeOptions
        if ($config.tfm -cne 'net10.0' -or $config.frameworks.Count -ne 2 -or
            ($config.frameworks.name | Sort-Object) -join ',' -cne 'Microsoft.NETCore.App,Microsoft.WindowsDesktop.App' -or
            @($config.frameworks | Where-Object version -cne '10.0.0').Count -or
            $config.ContainsKey('includedFrameworks') -or $config.ContainsKey('rollForward')) {
            throw 'Lite framework mismatch'
        }
    }
    $expected.Add($rel,(Get-FileHash -LiteralPath $source).Hash)
}
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($line in Get-Content -LiteralPath "$Folder/SHA256SUMS.txt") {
    $hash,$rel = $line -split '  ',2
    if (!$seen.Add($rel) -or !$expected.ContainsKey($rel) -or $expected[$rel] -cne $hash) {
        throw "Manifest mismatch: $rel"
    }
}
if ($seen.Count -ne 46 -or $expected.Count -ne 46) { throw 'Incomplete manifest' }
$expected.Add('SHA256SUMS.txt',(Get-FileHash -LiteralPath "$Folder/SHA256SUMS.txt").Hash)
$zip = [IO.Compression.ZipFile]::OpenRead("$Folder.zip")
try {
    $seen.Clear()
    foreach ($entry in $zip.Entries) {
        $key = $entry.FullName
        if (!$key.StartsWith("$name/",[StringComparison]::Ordinal) -or !$seen.Add($key) -or
            !$expected.ContainsKey($key.Substring($name.Length+1))) { throw "Unexpected ZIP entry: $key" }
    }
    if ($seen.Count -ne $expected.Count) { throw 'Incomplete ZIP' }
} finally { $zip.Dispose() }
[IO.Compression.ZipFile]::ExtractToDirectory("$Folder.zip",$Extract)
foreach ($base in $Folder,"$Extract/$name") {
    $seen.Clear()
    foreach ($file in Get-ChildItem -LiteralPath $base -Force -Recurse) {
        if ($file.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected link' }
        if ($file.PSIsContainer) { continue }
        $rel = [IO.Path]::GetRelativePath($base,$file.FullName).Replace('\','/')
        if (!$seen.Add($rel) -or !$expected.ContainsKey($rel) -or
            (Get-FileHash -LiteralPath $file.FullName).Hash -cne $expected[$rel]) { throw "Hash mismatch: $rel" }
    }
    if ($seen.Count -ne $expected.Count) { throw "Unexpected file count: $base" }
}
if (!$name.StartsWith($packagePrefix,[StringComparison]::Ordinal) -or
    $name.Substring($packagePrefix.Length) -cnotmatch '^[A-Za-z0-9_-]+$') {
    throw 'Unified package name mismatch'
}
if (!$AppSource -and !$TrustedZipHash) {
    Write-Warning 'Consistency only. Application origin NOT verified. Supply -TrustedZipHash from an independent source.'
}
'Checked 47 Lite files in folder and ZIP (system runtime, 20 demo, 15 assemblies, one root EXE)'
