#requires -Version 7.2
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
$base = (Resolve-Path -LiteralPath $Folder).Path
# Only the fresh, verified portable folder. Do not inspect installed tools or certificate stores.
$rows = foreach ($file in Get-ChildItem -LiteralPath $base -Recurse -File -Force) {
    $bytes = [IO.File]::ReadAllBytes($file.FullName)
    if ($bytes.Length -lt 2 -or $bytes[0] -ne 77 -or $bytes[1] -ne 90) { continue }
    $reader = [Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($bytes))
    try {
        $cert = $reader.PEHeaders.PEHeader.CertificateTableDirectory
        if ($cert.Size -and ($cert.RelativeVirtualAddress -le 0 -or
            $cert.RelativeVirtualAddress + $cert.Size -gt $bytes.Length)) { throw 'PE certificate table bounds' }
        $signed = Get-AuthenticodeSignature -LiteralPath $file.FullName
        [PSCustomObject]@{
            Group = if ($file.DirectoryName -eq $base) {'Project'} else {'Runtime'}
            Embedded = $cert.Size -gt 0
            Status = $signed.Status
            Microsoft = $signed.SignerCertificate.Subject -match 'O=Microsoft Corporation'
            Timestamp = $null -ne $signed.TimeStamperCertificate
        }
    } finally { $reader.Dispose() }
}
$rows | Group-Object Group,Embedded,Status,Microsoft,Timestamp | Select-Object Count,Name
$d3d = Get-Item -LiteralPath "$base/runtime/shared/Microsoft.WindowsDesktop.App/10.0.16/D3DCompiler_47_cor3.dll"
$d3d.VersionInfo | Select-Object OriginalFilename,InternalName | Format-List
Get-AuthenticodeSignature -LiteralPath $d3d.FullName | Select-Object Status | Format-List
