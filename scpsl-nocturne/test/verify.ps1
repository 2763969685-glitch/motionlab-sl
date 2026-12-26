$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $sdk=dotnet --list-sdks|Where-Object {$_ -match '^\d+\.\d+\.\d+ \['}|Select-Object -Last 1
    if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Install .NET SDK 8 or newer'}
    $csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $null=New-Item -ItemType Directory build -Force
    foreach($variant in 'NOCTURNE','VESPER'){
        & dotnet $csc "/define:$variant" /nologo /nostdlib+ /langversion:latest /target:exe /warnaserror+ /out:build\Checks.exe "/r:$net\mscorlib.dll" "/r:$net\System.dll" "/r:$net\System.Core.dll" src\Variant.cs src\Cycle.cs src\Canvas.cs src\Display.cs src\StreamBudget.cs test\Checks.cs
        if($LASTEXITCODE){throw 'Check build failed'}
        & .\build\Checks.exe
        if($LASTEXITCODE){throw 'Tests failed'}
    }
    & .\test\pair\run.ps1
}finally{Pop-Location}
