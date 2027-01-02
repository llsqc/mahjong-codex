# Source paths are relative to this checkout, never to the candidate.
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$noticeHash = '387F2A4D457D0885D65589C117DAB1BB9F36F2B8E0DFDCF807855078B05F5450'
$documents = @{
    'README.txt' = "$PSScriptRoot/Unified.txt"
}
foreach ($doc in 'LICENSE','NOTICE','THIRD_PARTY_NOTICES.md','PRIVACY.md','RELEASE.md') {
    $documents[$doc] = "$repo/$doc"
}
