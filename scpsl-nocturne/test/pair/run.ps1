$ErrorActionPreference='Stop'
Push-Location (Resolve-Path "$PSScriptRoot/../..")
try {
    $sdk=dotnet --list-sdks|Where-Object {$_ -match '^\d+\.\d+\.\d+ \['}|Select-Object -Last 1
    if(!$sdk -or $sdk -notmatch '^(\S+) \[(.+)\]$'){throw 'Install .NET SDK 8 or newer'}
    $csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $null=New-Item -ItemType Directory work\pair-harness -Force
    function Build-PairTest {
        & dotnet $csc /nologo /nostdlib+ /langversion:latest /warnaserror+ "/r:$net\mscorlib.dll" "/r:$net\System.dll" "/r:$net\System.Core.dll" @args
        if($LASTEXITCODE){throw 'Test assembly failed to build'}
    }
    Build-PairTest /target:library /out:work\pair-harness\Game.dll test\pair\Game.cs
    foreach($kind in 'Vesper','Nocturne'){
        Build-PairTest /target:library "/define:$($kind.ToUpperInvariant())" "/out:work\pair-harness\$kind.Test.dll" /r:work\pair-harness\Game.dll src\Variant.cs src\Cycle.cs src\Canvas.cs src\Display.cs src\Goggles.cs src\Plugin.cs src\StreamBudget.cs test\pair\Devices.cs
    }
    Build-PairTest /target:exe /out:work\pair-harness\Run.exe /r:work\pair-harness\Game.dll test\pair\Run.cs
    Set-Location work\pair-harness
    foreach($order in 'Vesper','Nocturne','Nocturne Vesper','Vesper Nocturne'){
        $names=$order.Split(' ')
        & .\Run.exe @names
        if($LASTEXITCODE){throw "Pair checks failed for $order"}
    }
}finally{Pop-Location}
