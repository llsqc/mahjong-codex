# Guard against reusing a test-built apphost or managed DLLs from another output.
function Assert-PortableBinaries([string]$Folder, [string]$Workspace, [switch]$WithHistory, [switch]$WithPractice) {
    $images = @(Get-ChildItem -LiteralPath $Folder -File -Filter 'MahjongCodex.*' | Where-Object Extension -in '.exe','.dll')
    if ($images.Count -ne (16 + 2 * [int]$WithHistory.IsPresent + 2 * [int]$WithPractice.IsPresent)) { throw 'Unexpected portable image count' }
    foreach ($image in $images) {
        $bytes = [IO.File]::ReadAllBytes($image.FullName)
        $raw = [Text.Encoding]::Latin1.GetString($bytes)
        foreach ($text in @([Text.Encoding]::UTF8.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes),[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1))) {
            if ($text -match '\.worktrees[\\/]' -or $text.Replace('/','\').Contains($Workspace,[StringComparison]::OrdinalIgnoreCase)) {
                throw "Local path in $($image.Name)"
            }
        }
        if ($image.Extension -eq '.dll') {
            $reader = [System.Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($bytes))
            try {
                if (($reader.ReadDebugDirectory() | Where-Object Type -in 'CodeView','EmbeddedPortablePdb') -or $raw -match '\.pdb\b') {
                    throw "Managed debug data in $($image.Name)"
                }
            } finally { $reader.Dispose() }
        } else {
            # SDK 10.0.405 apphost stores AppLocal | AppRelative (0x03), reserved 0, UTF-8 path and NUL.
            if (!$raw.Contains(([string][char]3 + [char]0 + 'runtime' + [char]0))) {
                throw 'Missing private apphost search policy'
            }
        }
    }
}
