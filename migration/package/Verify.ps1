#requires -Version 7.2
param([Parameter(Mandatory)][string]$Folder,[Parameter(Mandatory)][string]$Extract)
$ErrorActionPreference = 'Stop'
$name = Split-Path -Leaf $Folder
$zipHash = (Get-FileHash -LiteralPath "$Folder.zip").Hash
if ((Get-Content -Raw -LiteralPath "$Folder.zip.sha256").Trim() -cne "$zipHash  $name.zip") {
    throw 'ZIP SHA256 mismatch'
}
if (Test-Path -LiteralPath $Extract) { throw 'Use a fresh extraction directory' }
[IO.Compression.ZipFile]::ExtractToDirectory("$Folder.zip",$Extract)
$expected = @{}
foreach ($line in Get-Content -LiteralPath "$Folder/SHA256SUMS.txt") {
    $hash,$rel = $line -split '  ',2
    $expected.Add($rel,$hash)
}
if ($expected.Count -ne 523 -or @($expected.Keys -like 'runtime/*').Count -ne 479 -or
    @($expected.Keys -like 'demo-v1/*').Count -ne 20 -or @($expected.Keys -like 'MahjongCodex.*.dll').Count -ne 15 -or
    @($expected.Keys -match '^[^/]+\.exe$').Count -ne 1 -or !$expected.ContainsKey('MahjongCodex.exe')) {
    throw 'Unexpected Unified inventory'
}
foreach ($line in Get-Content -LiteralPath "$PSScriptRoot/runtime-10.0.16.sha256") {
    $hash,$rel = $line -split '  ',2
    if ($expected["runtime/$rel"] -ne $hash) { throw "Runtime mismatch: $rel" }
}
$expected.Add('SHA256SUMS.txt',(Get-FileHash -LiteralPath "$Folder/SHA256SUMS.txt").Hash)
foreach ($base in $Folder,$Extract) {
    $files = @(Get-ChildItem -LiteralPath $base -File -Force -Recurse)
    if ($files.Count -ne $expected.Count) { throw "Unexpected file count: $base" }
    foreach ($file in $files) {
        $rel = [IO.Path]::GetRelativePath($base,$file.FullName).Replace('\','/')
        if ($base -eq $Extract) {
            if (!$rel.StartsWith("$name/")) { throw 'Unexpected ZIP root' }
            $rel = $rel.Substring($name.Length+1)
        }
        if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne $expected[$rel]) { throw "Hash mismatch: $rel" }
    }
}
'Verified 524 files in folder and ZIP (479 runtime, 20 demo, 15 assemblies, one root EXE)'
