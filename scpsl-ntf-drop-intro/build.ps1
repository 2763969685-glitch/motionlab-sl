param(
    [string]$Managed = 'D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed',
    [string]$LabApi,
    [string]$Csc = 'D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe',
    [switch]$SkipAssets,
    [switch]$RenderPreview,
    [switch]$Check,
    [switch]$RequireServer
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if ($RequireServer) {
        if (!(Test-Path -LiteralPath "$Managed\Northwood.SCPSL.dll" -PathType Leaf)) {
            throw 'Missing Northwood.SCPSL.dll in the selected Managed directory.'
        }
        $localLabApi = Join-Path $Managed 'LabApi.dll'
        if (!(Test-Path -LiteralPath $localLabApi -PathType Leaf) -or
            [Reflection.AssemblyName]::GetAssemblyName($localLabApi).Version.Major -ne 2) {
            throw 'The selected server must contain LabAPI 2.x.'
        }
        if ($LabApi -and (Get-FileHash -LiteralPath $LabApi).Hash -ne (Get-FileHash -LiteralPath $localLabApi).Hash) {
            throw 'LabAPI override differs from the selected server.'
        }
        $LabApi = $localLabApi
    }
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\obj")
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\bin")
    if (-not $SkipAssets) {
        Write-Host '[1/4] Baking 3D stage (assets\NtfDrop.stage) & reference mix (assets\NtfDrop.pcm)...'
        & python 'tools\ntf_stage.py'
        if ($LASTEXITCODE) { throw 'Stage baking failed' }
        & python 'tools\ntf_sound.py'
        if ($LASTEXITCODE) { throw 'Audio import failed' }
    }

    $flags = @('/nologo', '/optimize+', '/warnaserror+', '/langversion:latest', '/nullable:enable', '/deterministic+', '/utf8output', '/codepage:65001')

    Write-Host '[2/4] Compiling & verifying C# DisplayKit HUD (4-man, 8-man overflow, compact)...'
    $hudSrc = @('src\HudNode.cs', 'src\SquadRoster.cs', 'src\NtfHud.cs')
    & $Csc @flags '/target:exe' '/r:System.Web.Extensions.dll' '/out:obj\ExportHud.exe' @hudSrc 'preview\ExportHud.cs'
    if ($LASTEXITCODE) { throw 'HUD validator compilation failed' }
    & '.\obj\ExportHud.exe' 'obj\hud_preview.json'
    if ($LASTEXITCODE) { throw 'HUD frame validation failed' }

    if (-not $LabApi) {
        $LabApi = Join-Path $Managed 'LabApi.dll'
        if (!(Test-Path -LiteralPath $LabApi) -or [Reflection.AssemblyName]::GetAssemblyName($LabApi).Version.Major -ne 2) {
            $LabApi = "$env:USERPROFILE\.nuget\packages\northwood.labapi\2.0.0-beta.1\lib\net48\LabApi.dll"
        }
    }
    if ([Reflection.AssemblyName]::GetAssemblyName($LabApi).Version.Major -ne 2) {
        throw "LabAPI 2.x required (found $LabApi)"
    }

    Write-Host "[3/4] Compiling SL 15.0 LabAPI 2.0 plugin (bin\NtfDropIntro.dll) using $LabApi..."
    $refs = @("/r:$LabApi", "/r:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\netstandard.dll")
    foreach ($dep in 'UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.UIElementsModule','UnityEngine.TextRenderingModule','CommandSystem.Core','Mirror') {
        $refs += "/r:$Managed\$dep.dll"
    }
    if (Test-Path -LiteralPath "$Managed\Northwood.SCPSL.dll") {
        $refs += "/r:$Managed\Northwood.SCPSL.dll"
    } else {
        Write-Warning 'Offline compatibility build (Northwood.SCPSL.dll not present locally). Runtime types bind on SL 15.0 server.'
    }

    $pluginSrc = @(
        'src\HudNode.cs',
        'src\SquadRoster.cs',
        'src\NtfHud.cs',
        'src\DisplayView.cs',
        'src\Kit.cs',
        'src\Stage.cs',
        'src\Seat.cs',
        'src\EntrySound.cs',
        'src\NtfService.cs',
        'src\Plugin.cs'
    )
    & $Csc @flags @refs '/target:library' '/out:bin\NtfDropIntro.dll' `
        '/resource:assets\NtfDrop.stage,NtfDrop.stage' `
        '/resource:assets\NtfDrop.pcm,NtfDrop.pcm' `
        @pluginSrc
    if ($LASTEXITCODE) { throw 'Plugin DLL compilation failed' }

    $dll = Get-Item -LiteralPath 'bin\NtfDropIntro.dll'
    Write-Host "Built $($dll.FullName) ($($dll.Length) bytes)"

    # Verify what will actually ship, even on a -SkipAssets build.
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll.FullName))
    foreach ($name in 'NtfDrop.stage','NtfDrop.pcm') {
        $stream = $assembly.GetManifestResourceStream($name)
        if ($null -eq $stream) { throw "Missing embedded $name" }
        try {
            if ((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne
                (Get-FileHash -LiteralPath "assets\$name" -Algorithm SHA256).Hash) {
                throw "Embedded resource differs from baked $name"
            }
        } finally { $stream.Dispose() }
    }
    Write-Host 'Embedded stage and audio OK (SHA-256).'

    if ($Check) {
        & '.\tests\RuntimeChecks.ps1' -Csc $Csc
        if ($LASTEXITCODE) { throw 'Offline runtime checks failed' }
    }
    if ($RenderPreview) {
        Write-Host '[4/4] Rendering full and compact 1080p60 movies, sheets and key stills...'
        & python 'tools\preview_render.py' --sheet
        if ($LASTEXITCODE) { throw '3D sheet render failed' }
        & python 'tools\preview_render.py' --sheet --hud
        if ($LASTEXITCODE) { throw 'HUD contact sheet render failed' }
        foreach ($shot in @(
            @('01.54', 'Act1_Airlift_154.jpg'),
            @('02.80', 'Act1_Close_280.jpg'),
            @('15.42', 'Act6_ScanDecode_1542.jpg'),
            @('16.35', 'Act6_HeroShot_1635.jpg'),
            @('20.35', 'Act7_Site02_2035.jpg')
        )) {
            & python 'tools\preview_render.py' --still $shot[0] --output "preview\$($shot[1])"
            if ($LASTEXITCODE) { throw 'Key still render failed' }
        }
        & python 'tools\preview_render.py' --overflow --still 16.35 --output 'preview\Act6_8Players_1635.jpg'
        if ($LASTEXITCODE) { throw 'Eight-player still render failed' }
        & python 'tools\preview_render.py' --movie
        if ($LASTEXITCODE) { throw 'Full movie render failed' }
        & ffmpeg -v error -y -i 'preview\NtfDrop_Preview.mp4' -map 0:v:0 -map 0:a:0 -map_chapters -1 -map_metadata -1 -t 4.80 -frames:v 288 -c:v copy -af 'afade=t=out:st=4.63:d=0.17' -c:a aac -b:a 192k -movflags +faststart 'preview\NtfDrop_Approach.mp4'
        if ($LASTEXITCODE) { throw 'Opening excerpt export failed' }
        & python 'tools\preview_render.py' --movie --compact
        if ($LASTEXITCODE) { throw 'Compact movie render failed' }
        if ($Check -and !$SkipAssets) {
            & python 'tests\verify_assets.py' --movies
            if ($LASTEXITCODE) { throw 'Asset or movie validation failed' }
            & python 'tools\check_ntf_opus.py'
            if ($LASTEXITCODE) { throw 'Offline Opus test failed' }
        }
    }
} finally {
    Pop-Location
}
