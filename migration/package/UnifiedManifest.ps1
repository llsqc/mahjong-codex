# Source paths are relative to this checkout, never to the candidate.
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$documents = @{
    'README.txt' = "$PSScriptRoot/Unified.txt"
    'runtime-10.0.16.sha256' = "$PSScriptRoot/runtime-10.0.16.sha256"
}
foreach ($doc in 'LICENSE','NOTICE','THIRD_PARTY_NOTICES.md','PRIVACY.md','RELEASE.md') {
    $documents[$doc] = "$repo/$doc"
}
