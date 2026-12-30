$ErrorActionPreference = "Stop"
# Run from the bench checkout in a fresh PowerShell process.
if (Test-Path .worktrees/akagi/scratch) { $cache = Join-Path $PWD ".worktrees\akagi\scratch" } else { $cache = Join-Path $PWD "..\akagi\scratch" }
New-Item -ItemType Directory -Force scratch/upstream,scratch/cargo | Out-Null
if (!(Test-Path scratch/upstream/native_bot)) {
    Copy-Item -Recurse "$cache\upstream\native_bot" scratch/upstream
}
if (!(Test-Path scratch/cargo/registry)) {
    Copy-Item -Recurse "$cache\cargo\registry" scratch/cargo
}
$hash = (Get-FileHash scratch/upstream/native_bot/weights/akagi4p.safetensors).Hash
if ($hash -ne "33C20AABA3F349EF689DF73B726224804DC4AAFF99922093D8F30CC38D709A1D") {
    throw "Unexpected Akagi four-player weights"
}
$env:CARGO_HOME="$PWD\scratch\cargo"
$env:CARGO_TARGET_DIR="$PWD\scratch\bench-target"
$env:TMP="$PWD\scratch"
$env:TEMP=$env:TMP
$env:RUSTFLAGS='-C link-self-contained=yes'
$env:PATH="$cache\rustup\toolchains\stable-x86_64-pc-windows-gnu\bin;$env:PATH"
New-Item -ItemType Directory -Force scratch/bench | Out-Null
Copy-Item src/akagi/Cargo.toml,src/akagi/Cargo.lock,scripts/bench/main.rs scratch/bench
cargo build --offline --locked --manifest-path scratch/bench/Cargo.toml --bin akagi-probe
exit $LASTEXITCODE
