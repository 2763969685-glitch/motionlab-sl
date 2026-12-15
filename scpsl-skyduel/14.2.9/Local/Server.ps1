# Windows PowerShell 5.1. The installed game and %APPDATA% are read-only.
[CmdletBinding()]
param(
    [ValidateSet('Prepare','Start','Stop','Status')]
    [string]$Action = 'Status',
    [string]$Root = 'D:\SkyDuel-3b1875b4',
    [string]$Installation = 'D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server',
    [string]$TestPlugin
)
$ErrorActionPreference = 'Stop'
$port = 28781
$utf = [Text.UTF8Encoding]::new($false)
$Root = [IO.Path]::GetFullPath($Root).TrimEnd('\')
if ($Root -notmatch '^[a-zA-Z]:\\[^\\]' -or $Root.Contains('"')) { throw '请选择本机的独立文件夹。' }
if ($TestPlugin -and $Action -ne 'Start') { throw '-TestPlugin 仅用于 Start。' }
$marker = Join-Path $Root '.skyduel-stage'
$stamp = 'SkyDuel isolated server v1 - UDP 28781'
$server = Join-Path $Root 'server'
$exe = Join-Path $server 'SCPSL.exe'
$data = Join-Path $server 'AppData'
$cfg = Join-Path $data "config\$port"
$api = Join-Path $data 'SCP Secret Laboratory\LabAPI'
$plugins = Join-Path $api "plugins\$port"
$conf = Join-Path $api "configs\$port\SkyDuel"
$loader = Join-Path $api "LabApi-$port.yml"
$runs = Join-Path $Root 'runs'
$latest = Join-Path $Root 'latest.txt'
$state = Join-Path $Root 'active.json'
$policy = Join-Path $server 'hoster_policy.txt'
$game = Join-Path $cfg 'config_gameplay.txt'
$gameTemplate = Join-Path $server 'ConfigTemplates\config_gameplay.template.txt'
$pluginFile = Join-Path $plugins 'SkyDuel.dll'
$packageFile = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\build\SkyDuel.dll'))
$policyText = @'
gamedir_for_configs: true
server_ip: 127.0.0.1
ipv4_bind_ip: 127.0.0.1
ipv6_bind_ip: ::1
'@
$gameText = @"
server_name: SkyDuel | Free Birds and Valkyrie
server_ip: 127.0.0.1
ipv4_bind_ip: 127.0.0.1
ipv6_bind_ip: ::1
online_mode: false
forward_ports: false
enable_query: false
query_bind_ip1: 127.0.0.1
query_bind_ip2: ::1
contact_email: default
enable_sync_command_binding: false
use_reserved_slots: false
idle_mode_enabled: false
afk_time: 0
server_tickrate: 60
end_round_on_one_player: false
save_metrics: false
port_queue:
 - $port
"@

function Assert-LocalItem([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "不允许链接或目录联接 $Path" }
}
function Write-LocalText([string]$Path, [string]$Text) {
    if (Test-Path -LiteralPath $Path) { Assert-LocalItem $Path }
    [IO.File]::WriteAllText($Path, $Text, $utf)
}
function Set-LocalLoader([string]$QAPath = '') {
    # Extra smoke-test assemblies live in the run folder, never in the server tree.
    $yaml = @'
dependency_paths:
- $port
plugin_paths:
- $port
'@
    if ($QAPath) { $yaml += [Environment]::NewLine + "- '" + $QAPath.Replace("'","''") + "'" }
    Write-LocalText $loader ($yaml + [Environment]::NewLine + 'load_unsupported_plugins: false' + [Environment]::NewLine)
}
function Get-SkyProcess {
    if (![IO.File]::Exists($state)) { return }
    Assert-LocalItem $state
    $record = [IO.File]::ReadAllText($state) | ConvertFrom-Json
    $p = Get-Process -Id ([int]$record.ProcessId) -ErrorAction SilentlyContinue
    if (!$p) { return }
    if ($p.Path -ne $exe -or $p.StartTime.ToUniversalTime().Ticks.ToString() -ne $record.StartTicks) {
        throw '保存的 PID 已属于其他进程，未对它执行任何操作。'
    }
    return $p
}
function Assert-ServerStopped {
    if (Get-Process -Name SCPSL -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
        throw '该副本仍在运行。请先用 Stop 停止已登记的副本。'
    }
}
function Stop-SkyProcess([Diagnostics.Process]$p) {
    if (!$p -or $p.HasExited) { return }
    $owned = Get-SkyProcess
    if (!$owned -or $p.Id -ne $owned.Id) { throw '无法验证副本的进程身份，停止操作已取消。' }
    $p.Kill()
    if (!$p.WaitForExit(8000)) { throw '正在等待副本停止，请稍后检查状态。' }
}
function Reset-LocalSession {
    Assert-ServerStopped
    if ([IO.File]::Exists($state)) { Remove-Item -LiteralPath $state -Force }
    if ([IO.File]::Exists($loader)) { Set-LocalLoader }
}
function Copy-LocalRuntime {
    Assert-LocalItem $Installation
    $base = (Get-Item -LiteralPath $Installation).FullName.TrimEnd('\') + '\'
    $lab = Join-Path $base 'SCPSL_Data\Managed\LabApi.dll'
    $v = [Reflection.AssemblyName]::GetAssemblyName($lab).Version
    if ($v.ToString() -ne '1.1.7.0') { throw "此测试包适配 LabAPI 1.1.7.0，当前专服为 $v。" }
    # Copy only the Steam runtime. Ignore the original host's config, logs and plugins.
    $names = 'SCPSL.exe','UnityPlayer.dll','steam_appid.txt','steamclient.dll','steamclient64.dll',
        'steamwebrtc.dll','steamwebrtc64.dll','tier0_s.dll','tier0_s64.dll','vstdlib_s.dll','vstdlib_s64.dll'
    $items = @(
        foreach ($name in $names) { Get-Item -LiteralPath (Join-Path $base $name) }
        foreach ($name in 'config_gameplay','config_remoteadmin','config_sharing','shared_groups','shared_groups_members') {
            Get-Item -LiteralPath (Join-Path $base "ConfigTemplates\$name.template.txt")
        }
        foreach ($dir in 'MonoBleedingEdge','SCPSL_Data','Translations\en','D3D12') {
            $path = Join-Path $base $dir
            Assert-LocalItem $path
            Get-ChildItem -LiteralPath $path -File -Recurse -Force
        }
    )
    foreach ($file in $items) {
        if (($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $file.FullName -match '\\(AppData|LabAPI|Logs|Backups|UserData)\\|\.bak$|\.log$|\.ya?ml$') {
            throw "专服运行目录内有不应复制的文件 $($file.Name)"
        }
        $target = Join-Path $server $file.FullName.Substring($base.Length)
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($file.FullName, $target, $true)
    }
    Write-LocalText (Join-Path $Root '.runtime-ready') $v.ToString()
    Write-Output "独立专服已准备，共 $($items.Count) 个运行文件。"
}
function Set-LocalStage {
    Assert-ServerStopped
    Assert-LocalItem $packageFile
    if (![IO.File]::Exists((Join-Path $Root '.runtime-ready')) -or ![IO.File]::Exists($exe)) {
        Copy-LocalRuntime
    }
    foreach ($dir in $cfg,$plugins,$conf,$runs,(Join-Path $api "dependencies\$port")) {
        [void][IO.Directory]::CreateDirectory($dir)
    }
    foreach ($dir in 'plugins','dependencies') {
        foreach ($file in Get-ChildItem -LiteralPath (Join-Path $api $dir) -Filter '*.dll' -File -Recurse -Force) {
            if ($file.FullName -ne $pluginFile) { throw "独立副本中发现额外的 DLL，已取消启动 $($file.Name)" }
        }
    }
    Write-LocalText $policy $policyText
    Write-LocalText $game $gameText
    Write-LocalText $gameTemplate $gameText
    Write-LocalText (Join-Path $conf 'config.yml') 'arcade_server: true'
    Set-LocalLoader
    [IO.File]::Copy($packageFile, $pluginFile, $true)
    $hash = (Get-FileHash -LiteralPath $pluginFile -Algorithm SHA256).Hash
    if ($hash -ne (Get-FileHash -LiteralPath $packageFile -Algorithm SHA256).Hash) { throw '插件副本校验失败。' }
    if ([IO.File]::ReadAllText($policy) -cne $policyText -or [IO.File]::ReadAllText($game) -cne $gameText -or
        [IO.File]::ReadAllText($gameTemplate) -cne $gameText) { throw '本机隔离配置校验失败。' }
    if ([IO.File]::Exists($state)) { Remove-Item -LiteralPath $state -Force }
    Write-Output "SkyDuel.dll  SHA256 $hash"
}
function Get-LocalBindings([int]$Number) {
    foreach ($kind in 'MSFT_NetUDPEndpoint','MSFT_NetTCPConnection') {
        Get-CimInstance -Namespace root/StandardCimv2 -ClassName $kind -Filter "OwningProcess=$Number" -OperationTimeoutSec 6 -ErrorAction Stop
    }
}
function Test-SkyBindings([int]$Number) {
    $v4 = $v6 = $false
    foreach ($b in Get-LocalBindings $Number) {
        $tcp = $b.CimClass.CimClassName -eq 'MSFT_NetTCPConnection'
        if ($tcp -and $b.State -ne 2) { continue }
        # Ignore transient UDP client sockets allocated by Windows, not game listeners.
        if (!$tcp -and $b.LocalPort -ge 49152) { continue }
        if ($tcp -or $b.LocalPort -ne $port -or $b.LocalAddress -notin '127.0.0.1','::1') {
            throw '检测到非预期监听端口或地址。'
        }
        if ($b.LocalAddress -eq '127.0.0.1') { $v4 = $true } else { $v6 = $true }
    }
    return $v4 -and $v6
}
function Read-ServerLog([string]$Path) {
    if (![IO.File]::Exists($Path)) { return '' }
    $f = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try {
        $r = [IO.StreamReader]::new($f)
        try { return $r.ReadToEnd() } finally { $r.Dispose() }
    } finally { $f.Dispose() }
}
function Start-SkyServer {
    $net = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties()
    if (@($net.GetActiveUdpListeners()) + @($net.GetActiveTcpListeners()) | Where-Object { $_.Port -eq $port }) {
        throw "端口 $port 已占用，未操作占用它的进程。"
    }
    [void](Get-LocalBindings $PID)
    $run = Join-Path $runs ([DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff'))
    [void][IO.Directory]::CreateDirectory($run)
    $out = Join-Path $run 'stdout.log'
    $err = Join-Path $run 'stderr.log'
    $log = Join-Path $run 'unity.log'
    Write-LocalText $latest $run
    Write-Output "Logs $run"
    $child = $null
    $ready = $recorded = $false
    try {
        if ($TestPlugin) {
            $extra = Get-Item -LiteralPath $TestPlugin
            if ($extra.Extension -ine '.dll' -or $extra.Name -ieq 'SkyDuel.dll') { throw '额外测试件必须是不同名称的 DLL。' }
            $qa = Join-Path $run 'qa'
            [void][IO.Directory]::CreateDirectory($qa)
            [IO.File]::Copy($extra.FullName, (Join-Path $qa $extra.Name), $false)
            Set-LocalLoader $qa
        }
        $arguments = @('-batchmode','-nographics','-silent-crashes','-stdout',"-port$port",'-cs:api',
            '-appdatapath',('"{0}"' -f $data),'-configpath',('"{0}"' -f $cfg),'-logFile',('"{0}"' -f $log))
        # Stage preparation and WMI warmup are separate from game startup.
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $child = Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $server -WindowStyle Hidden -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
        # The OS may report a PID before it exposes the new image path. Keep
        # our own handle until the exact executable and start time are visible.
        $identified = $false
        for ($i = 0; $i -lt 120; $i++) {
            if ($child.HasExited) { throw '专服在程序加载阶段结束，日志已保留。' }
            $candidate = Get-Process -Id $child.Id -ErrorAction SilentlyContinue
            if ($candidate -and $candidate.Path -eq $exe -and
                $candidate.StartTime.ToUniversalTime().Ticks -eq $child.StartTime.ToUniversalTime().Ticks) {
                $identified = $true
                break
            }
            Start-Sleep -Milliseconds 50
        }
        if (!$identified) { throw '未能核实刚启动的专服进程。' }
        $record = [ordered]@{
            ProcessId = $child.Id
            StartTicks = $child.StartTime.ToUniversalTime().Ticks.ToString()
            RunDirectory = $run
            Port = $port
            QA = [bool]$TestPlugin
        }
        Write-LocalText $state ($record | ConvertTo-Json)
        $recorded = $true
        if ($child.HasExited) { throw '专服在启动时退出。' }
        while ($clock.Elapsed.TotalSeconds -lt 105) {
            if ($child.HasExited) { throw "专服提前退出，代码 $($child.ExitCode)。" }
            $bound = Test-SkyBindings $child.Id
            $output = (Read-ServerLog $log) + (Read-ServerLog $out)
            if ($output.Contains('[ERROR] [SkyDuel]') -or $output.Contains('[ERROR] [LabApi] [LOADER]')) {
                throw "插件启动报错，详见 $log"
            }
            if ($output.Contains('Server starting at all IPv') -or $output.Contains('Online mode is ENABLED') -or
                $output.Contains('[SkyDuel] Ready | arcade=False') -or $output.Contains('[SkyDuel] Key registration:') -or
                $output.Contains('Failed to load LabAPI configuration')) { throw '专服未按本机街机模式启动。' }
            if ($bound -and $output.Contains("Config files loaded from $cfg") -and
                $output.Contains('Online mode is DISABLED') -and $output.Contains('Query port disabled in config!') -and
                $output.Contains("Server starting at IPv4 127.0.0.1 and port $port") -and
                $output.Contains("Server starting at IPv6 ::1 and port $port") -and
                $output.Contains("WON'T be visible on the public list due to online_mode turned off") -and
                $output.Contains('[SkyDuel] Ready | arcade=True') -and $output.Contains('Waiting for players')) {
                Write-LocalText (Join-Path $run 'listeners.txt') "UDP 127.0.0.1:$port  UDP [::1]:$port  offline, no query, SkyDuel arcade=True, Waiting for players"
                $ready = $true
                Write-Output "READY  PID $($child.Id)  仅本机可用。打开匹配版本的 SL，直连 127.0.0.1:$port"
                return
            }
            Start-Sleep -Milliseconds 300
        }
        throw "未在限时内确认插件、等待玩家状态和双栈回环，已取消启动。日志目录 $run"
    } finally {
        if (!$ready) {
            if ($child -and !$child.HasExited) {
                if ($recorded) { Stop-SkyProcess $child }
                else { $child.Kill(); [void]$child.WaitForExit(8000) }
            }
            Reset-LocalSession
        }
    }
}
if (![IO.File]::Exists($marker)) {
    if ($Action -in 'Status','Stop') { Write-Output 'STOPPED  尚未准备本机副本。'; return }
    if (Test-Path -LiteralPath $Root) {
        Assert-LocalItem $Root
        if (Get-ChildItem -LiteralPath $Root -Force) { throw "目标目录不为空且无本项目标记，请改用空目录 $Root" }
    }
    [void][IO.Directory]::CreateDirectory($Root)
    Write-LocalText $marker $stamp
}
Assert-LocalItem $Root
Assert-LocalItem $marker
if ([IO.File]::ReadAllText($marker) -cne $stamp) { throw '本机副本标记不匹配。' }
if (Get-ChildItem -LiteralPath $Root -Force -Recurse -Attributes ReparsePoint) { throw '副本中存在链接或目录联接，操作已取消。' }
$gate = [IO.File]::Open((Join-Path $Root '.launch.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
try {
    $running = Get-SkyProcess
    if ($Action -eq 'Stop') {
        if ($running) { Stop-SkyProcess $running }
        Reset-LocalSession
        Write-Output 'STOPPED  本地专服已停止。'
    } elseif ($Action -eq 'Status' -or ($running -and $Action -eq 'Start')) {
        if (!$running) { Assert-ServerStopped; Write-Output 'STOPPED  本地专服未运行。'; return }
        if ($TestPlugin) { throw '本地专服已经运行，请先停止再加载新测试件。' }
        $active = [IO.File]::ReadAllText($state) | ConvertFrom-Json
        if ($Action -eq 'Start' -and $active.QA) { throw '当前为开发测试进程，请先停止，再启动正常对局。' }
        if (!(Test-SkyBindings $running.Id)) { throw '进程仍在运行，未确认回环监听。' }
        Write-Output "RUNNING  PID $($running.Id)  QA=$($active.QA)  127.0.0.1:$port"
        Write-Output "Logs $($active.RunDirectory)"
    } else {
        if ($running) { throw '请先停止本机副本再刷新文件。' }
        Set-LocalStage
        if ($Action -eq 'Start') { Start-SkyServer }
        else { Write-Output "PREPARED  $server  UDP $port，未启动进程。" }
    }
} finally { $gate.Dispose() }
