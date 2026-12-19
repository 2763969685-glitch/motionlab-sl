param([string]$Csc = 'D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe')

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot '..')
try {
    $output = 'obj\runtime-test'
    [void](New-Item -ItemType Directory -Path $output -Force)
    # Match the assembly identity checked by the private reflection adapter.
    # This is a local test executable only. No server DLLs or network are used.
    $exe = "$output\Northwood.SCPSL.exe"
    $sources = @('src\HudNode.cs','src\SquadRoster.cs','src\NtfHud.cs','src\Kit.cs',
        'src\Stage.cs','src\Seat.cs','src\EntrySound.cs','src\NtfService.cs',
        'tests\RuntimeDoubles.cs','tests\RuntimeChecks.cs')
    & $Csc '/nologo' '/optimize+' '/warnaserror+' '/langversion:latest' '/nullable:enable' `
        '/utf8output' '/codepage:65001' '/target:exe' "/out:$exe" '/r:System.Numerics.dll' `
        '/resource:assets\NtfDrop.stage,NtfDrop.stage' '/resource:assets\NtfDrop.pcm,NtfDrop.pcm' @sources
    if ($LASTEXITCODE) { throw 'Runtime check compilation failed' }
    & ".\$exe"
    if ($LASTEXITCODE) { throw 'Runtime checks failed' }
} finally {
    Pop-Location
}
