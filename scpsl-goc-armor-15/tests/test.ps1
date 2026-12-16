param([string]$Csc='D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe')
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    & $Csc /nologo /langversion:latest /nullable:enable /warnaserror+ /utf8output /codepage:65001 /r:System.Numerics.dll /target:exe '/out:tests\Northwood.SCPSL.exe' '/resource:suit.txt,Goc09.suit' '/resource:coats.txt,Goc09.coats' /define:TEST_HOST GocArmor.cs Fit.cs Suit.cs tests\Host.cs tests\Cases.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & .\tests\Northwood.SCPSL.exe
    if ($LASTEXITCODE) { throw 'Test failed' }
} finally {Pop-Location}
