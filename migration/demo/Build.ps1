param([string]$Name = "MahjongCodex-Demo-win-x64")
$ErrorActionPreference = "Stop"
if ($Name -notmatch '^[A-Za-z0-9][A-Za-z0-9_-]*$') { throw 'Invalid folder name' }
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$out = Join-Path $root "scratch/$Name"
$data = Join-Path $root 'scratch/demo-v1'
if (Test-Path -LiteralPath $out) { throw 'Choose a fresh output name' }
if ((Get-ChildItem -LiteralPath $data -File).Count -ne 20) { throw 'Expected 20 records' }
Push-Location "$root/dotnet"
try {
    dotnet publish src/App/App.csproj -c Release --no-restore --no-self-contained -p:DebugType=None -p:DebugSymbols=false -p:UseAppHost=true -o $out -v:q
    if ($LASTEXITCODE) { throw 'Offline packaging failed' }
    $exe = Join-Path $out 'MahjongCodex.App.exe'
    $bytes = [IO.File]::ReadAllBytes($exe)
    $header = [BitConverter]::ToInt32($bytes,60)
    if ([BitConverter]::ToUInt16($bytes,$header+4) -ne 0x8664) { throw 'Expected x64' }
    $records = New-Item -ItemType Directory -Path "$out/demo-v1"
    foreach ($i in 1..20) {
        $file = 'demo-{0:D2}.json' -f $i
        Copy-Item -LiteralPath "$data/$file" -Destination $records.FullName
    }
    Copy-Item -LiteralPath "$PSScriptRoot/README.txt" -Destination $out
    $env:MAHJONG_DEMO_TEST_ROOT = $out
    dotnet test tests/App.Tests -c Release --no-restore --filter FullyQualifiedName~Task209 -v:q
    if ($LASTEXITCODE) { throw 'Packaged record check failed' }
    Get-ChildItem -LiteralPath $out -Recurse -File | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($out.Length+1)
        if ($relative -notmatch '^(MahjongCodex\.[A-Za-z.]+\.(dll|exe|json)|README\.txt|demo-v1[\\/]demo-\d\d\.json)$') { throw "Unexpected file $relative" }
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName).Hash,$relative
    } | Set-Content -LiteralPath "$root/scratch/$Name.sha256" -Encoding ascii
    Write-Output $exe
} finally {
    Remove-Item Env:MAHJONG_DEMO_TEST_ROOT -ErrorAction SilentlyContinue
    Pop-Location
}
