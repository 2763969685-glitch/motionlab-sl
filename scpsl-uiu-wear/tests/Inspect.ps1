param($Context)
$ErrorActionPreference='Stop'
$actors=@{}
foreach($name in 'lead','senior','occult','agent'){$actors[$name]=@{role='FacilityGuard';god=$false;spawnProtection=$false}}
$null=Start-LabScene -Role ClassD -Mortal -Actors $actors -Allow @('death','role')
$null=Invoke-LabInput @{id='settle';frames=165}
$reply=(Invoke-LabServer '/uiucheck setup') -join ' '
if($reply -notmatch 'UIUFIT_building'){throw $reply}
$end=[DateTime]::UtcNow.AddSeconds(50)
do{
    Start-Sleep -Milliseconds 500
    $reply=(Invoke-LabServer '/uiucheck read') -join ' '
    if([DateTime]::UtcNow -gt $end){throw $reply}
}until($reply -match 'UIUFIT_ready')
$null=Invoke-LabScreenshot -Name 'lead'
$reply=(Invoke-LabServer '/uiucheck play') -join ' '
if($reply -notmatch 'UIUFIT_recording'){throw $reply}
$null=Invoke-LabPlay -Capture @(22.5)
$reply=(Invoke-LabServer '/uiucheck read') -join ' '
if($reply -notmatch 'UIUFIT_clean'){throw $reply}
$null=Invoke-LabScreenshot -Name 'off'
$id=$Context.Actor.id
foreach($kit in 1,3){
    $reply=(Invoke-LabServer "/uiuwear on $id $kit") -join ' '
    if($reply -notmatch 'queued'){throw $reply}
    $end=[DateTime]::UtcNow.AddSeconds(15)
    do{
        Start-Sleep -Milliseconds 400
        $reply=(Invoke-LabServer '/uiuwear status') -join ' '
        if([DateTime]::UtcNow -gt $end){throw $reply}
    }until($reply -match "kit0$kit.*parts=233/233")
    $reply=(Invoke-LabServer "/uiulod inspect $id") -join ' '
    if($reply -notmatch "observedParts=0/233"){throw $reply}
    $null=Invoke-LabScreenshot -Name "wearer-$kit"
    Add-Content -Path "$($Context.Evidence)/uiu-ra.log" -Value $reply
}
$reply=(Invoke-LabServer "/uiuwear off $id") -join ' '
if($reply -notmatch 'removed'){throw $reply}
$reply=(Invoke-LabServer '/uiuwear status') -join ' '
Add-Content -Path "$($Context.Evidence)/uiu-ra.log" -Value $reply
if($reply -notmatch 'suits=0'){throw $reply}
