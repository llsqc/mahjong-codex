# The shipped README header is the single release/version input.
$header = Get-Content -LiteralPath "$PSScriptRoot/Unified.txt" -TotalCount 1
if ($header -cnotmatch '^MahjongCodex v(\d+\.\d+\.\d+)-rc\.([1-9]\d*) · Windows x64 · 本地候选 ([1-9]\d*)$') {
    throw 'Invalid Unified release header'
}
$release = "$($Matches[1])-rc.$($Matches[2])"
$fileVersion = "$($Matches[1]).$($Matches[2])"
$packagePrefix = "MahjongCodex-v$release-local$($Matches[3])-"

function Get-UnifiedCommit([string]$Root) {
    $sha = git -C $Root rev-parse --verify HEAD
    if ($LASTEXITCODE -or $sha -cnotmatch '^[0-9a-f]{40}$') { throw 'Expected full source commit' }
    return $sha
}
