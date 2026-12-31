#requires -Version 7.2
[CmdletBinding()]
param([string]$Feed)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
Push-Location $root
try {
    if (!(Test-Path -LiteralPath 'scratch/demo-v1/demo-20.json')) { throw 'Run restore_home.py first' }
    $sdk = (Get-Content dotnet/global.json -Raw | ConvertFrom-Json).sdk.version
    Push-Location dotnet
    try {
        if ((dotnet --version) -ne $sdk) { throw "Expected SDK $sdk" }
    } finally { Pop-Location }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
    $cache = Join-Path $root 'scratch/home-packages'
    $project = 'dotnet/tests/App.Tests'
    $argsRestore = @('restore', $project, '--locked-mode', '--packages', $cache, '-p:NuGetAudit=false')
    if ($Feed) {
        $source = (Resolve-Path -LiteralPath $Feed).Path
        if (![IO.Directory]::Exists($source)) { throw 'Expected a local feed' }
        $argsRestore += @('--source', $source)
    }
    & dotnet @argsRestore
    if ($LASTEXITCODE) { throw 'Locked restore failed' }
    $filter = 'FullyQualifiedName~Task218|FullyQualifiedName~Task219|FullyQualifiedName~Task223|FullyQualifiedName~Task225|FullyQualifiedName~Task227'
    dotnet test $project --no-restore -c Release --filter $filter
    if ($LASTEXITCODE) { throw 'Offline App tests failed' }
    $name = 'Home228-' + [guid]::NewGuid().ToString('N').Substring(0,8)
    & pwsh -NoProfile -File ./migration/package/Build.ps1 -Task228 -Feed $cache -Name $name
    if ($LASTEXITCODE) { throw 'Package build failed' }
    $folder = Join-Path $root "scratch/$name"
    $rows = @(Get-Content -LiteralPath "$folder/SHA256SUMS.txt")
    if ($rows.Count -ne 523 -or @(Get-ChildItem -LiteralPath $folder -File -Force -Recurse).Count -ne 524) {
        throw 'Unexpected inventory'
    }
    foreach ($row in $rows) {
        $hash,$rel = $row -split '  ',2
        if ((Get-FileHash -LiteralPath "$folder/$rel").Hash -ne $hash) { throw "Mismatch $rel" }
    }
    if ((Get-FileHash -LiteralPath "$folder.zip").Hash -ne ((Get-Content "$folder.zip.sha256") -split '  ')[0]) {
        throw 'Unexpected ZIP hash'
    }
    "Offline package verified: $folder/MahjongCodex.App.exe"
} finally { Pop-Location }
