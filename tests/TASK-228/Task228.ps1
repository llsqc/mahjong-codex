#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Zip, [switch]$Run)
$ErrorActionPreference = 'Stop'
$base = (Resolve-Path "$PSScriptRoot/../..").Path
$r2 = "$base/../csharp/scratch/MahjongCodex-V31-Portable-win-x64-098-R2.zip"
$rc3 = "$base/../cs-render/scratch/MahjongCodex-V31-win-x64-217rc3.zip"
$r2Hash = '0820AD239BAADC060D637E16D16DE3DB5AE013819128D9DDAE5B613F2312692B'
$rc3Hash = '5E9E1E2664625B3F9D95F31C3A2FB32314FFD48FC13C42FE0D437245D40C72AA'
if ((Get-FileHash -LiteralPath $r2).Hash -ne $r2Hash) { throw 'R2 changed' }
# Reject additional entries outside the extracted application directory as well.
$archivePath = (Resolve-Path -LiteralPath $Zip).Path
$prefix = [IO.Path]::GetFileNameWithoutExtension($archivePath) + '/'
$archive = [IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $archive.Entries) {
        $key = $entry.FullName
        if (!$key.StartsWith($prefix,[StringComparison]::Ordinal) -or !$paths.Add($key) -or
            $key.Contains('..') -or $key -notmatch '^[a-zA-Z0-9_.-]+(/[a-zA-Z0-9_.-]+)+$') {
            throw 'Unexpected ZIP path'
        }
    }
    if ($paths.Count -ne 524) { throw 'Unexpected ZIP size' }
} finally { $archive.Dispose() }
# Reuse the verified extraction, manifests, private runtime and RC3 rollback checks.
. "$base/tests/TASK-098/Verify.ps1" -Zip $Zip -OldZip $rc3 -Run:$Run
Assert-Hash $r2 $r2Hash
Assert-Hash $rc3 $rc3Hash
if (!$Run) { return }

Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$exe = Join-Path $dir 'MahjongCodex.App.exe'
$synthetic = Join-Path $dir 'config/synthetic.json'
if (Test-Path -LiteralPath $synthetic) { throw 'Demo wrote synthetic preferences' }
$info = [Diagnostics.ProcessStartInfo]::new($exe)
$info.UseShellExecute = $false
$info.ArgumentList.Add('--synthetic-log')
$info.WorkingDirectory = $folder
$info.Environment['PATH'] = "$env:SystemRoot\System32"
$info.Environment['DOTNET_ROOT_X64'] = $info.Environment['DOTNET_ROOT'] = "$folder/不存在"
$child = [Diagnostics.Process]::Start($info)
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 250
        $child.Refresh()
        if ($child.HasExited) { throw 'Early exit' }
    } until ($child.MainWindowTitle -eq 'Mahjong Codex · 合成联调' -or [DateTime]::UtcNow -gt $deadline)
    if ($child.Path -ne $exe -or $child.MainWindowTitle -ne 'Mahjong Codex · 合成联调') { throw 'Unexpected synthetic window' }
    $ui = [Windows.Automation.AutomationElement]
    $panel = $ui::FromHandle($child.MainWindowHandle)
    if ($panel.Current.ProcessId -ne $child.Id) { throw 'Unexpected PID' }
    function Find-PanelControl228([string]$label) {
        $panel.FindFirst([Windows.Automation.TreeScope]::Descendants,
            [Windows.Automation.PropertyCondition]::new($ui::NameProperty,$label))
    }
    (Find-PanelControl228 '偏好设置').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 400
    (Find-PanelControl228 '应用并返回').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 500
    $child.Refresh()
    foreach ($moduleName in 'hostfxr.dll','hostpolicy.dll','coreclr.dll','wpfgfx_cor3.dll') {
        $loaded = @($child.Modules | Where-Object ModuleName -eq $moduleName)
        if ($loaded.Count -ne 1 -or !$loaded[0].FileName.StartsWith("$runtime\",[StringComparison]::OrdinalIgnoreCase)) {
            throw "External or missing $moduleName"
        }
    }
} finally {
    if (!$child.HasExited -and $child.Path -eq $exe) {
        if (!$child.CloseMainWindow() -or !$child.WaitForExit(15000)) { throw "Close failed $($child.Id)" }
    }
}
if ($child.ExitCode -ne 0 -or (Get-ChildItem -LiteralPath $dir -Filter 'simulation-*' -Force)) { throw 'Synthetic cleanup' }
if (!(Get-Content -LiteralPath $synthetic -Raw | ConvertFrom-Json)) { throw 'Missing synthetic settings' }
Assert-Hash $config $copied
"PASS synthetic PID $($child.Id) exit 0, private modules, separate preferences, cleanup, R2 and RC3 unchanged"
