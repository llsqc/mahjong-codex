# Pinned SDK 10.0.405 win-x64 apphost: environment and global search only.
function Assert-LiteHost([byte[]]$Image) {
    $entry = 'MahjongCodex.App.dll' + [char]0
    if ($Image.Length -lt 152000 -or
        [BitConverter]::ToUInt16($Image,[BitConverter]::ToInt32($Image,60)+4) -ne 0x8664 -or
        $Image[151392] -ne 0x0C -or $Image[151393] -ne 0 -or $Image[151394] -ne 0 -or
        [Text.Encoding]::ASCII.GetString($Image,151904,$entry.Length) -cne $entry) {
        throw 'Unified apphost mismatch'
    }
}

# Guard against reusing a test-built apphost or managed DLLs from another output.
function Assert-PortableBinaries([string]$Folder, [string]$Workspace, [switch]$WithHistory, [switch]$WithPractice, [switch]$Lite) {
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
        } elseif ($Lite) {
            Assert-LiteHost $bytes
        } else {
            # SDK 10.0.405 apphost stores AppLocal | AppRelative (0x03), reserved 0, UTF-8 path and NUL.
            if (!$raw.Contains(([string][char]3 + [char]0 + 'runtime' + [char]0))) {
                throw 'Missing private apphost search policy'
            }
        }
    }
}
