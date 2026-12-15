# 在本机 SL 里玩云上交锋

本目录是 Windows 本机专服启动器。它使用安装好的 SCP Secret Laboratory Dedicated Server 和同一版本的游戏客户端。当前包按 **SL 14.2.9、LabAPI 1.1.7.0** 制作。15.0 测试版客户端与这套专服不匹配。

## 快速操作

在机库按 L 轮换标准、王牌和练习，开局后 L 仍切换亮度。C 为辅助飞行，J 或 K 开手动局。单人完赛后，左键再战，退格可以跳过决胜回放。启动器会给游戏进程最多 105 秒载入地图，看到 READY 再直连。

左边三条依次是空速、脉冲、机动。右侧显示对手充能、距离与护盾。右下角三个技能格会随操作高亮。对局中按 ~ 输入 `.skyduel hud` 可收起部分读数，再输一次展开。只影响自己当局的界面。

## 第一次试飞

1. 解压整个安装包，保留本目录与同级的 `build\SkyDuel.dll`。双击 `Start.cmd`。第一次会在 `D:\SkyDuel-3b1875b4\server` 建立专服副本，之后在每次启动前更新独立副本里的插件。
2. 看到 **READY** 后打开版本匹配的 SL，在直连框输入 `127.0.0.1:28781`。不需要管理员权限。关闭启动提示窗口后专服继续运行。
3. 进入机库后，按潜行键（默认 **C**）可开单人辅助，只需用鼠标跟随目标。也能按 ~ 输入 `.skyduel easy`。手动模式按 **J** 选择自由之鸟，按 **K** 选择女武神。战斗中用鼠标转向，跟住对方，按住左键到充满，每次按下只释放一次。若没有反应，在 Esc → 设置 → 服务器专属设置 → SkyDuel 绑定建议键，或输入 `.skyduel keys` 检查。J 翻滚冲刺，K 减速盘旋，V 切换座舱和跟拍视角，L 切换亮度，退格键退出对局。默认日光，进场按一次 L 即为最亮档。
4. 想查看是否仍在运行，双击 `Status.cmd`。结束后双击 `Stop.cmd`。停止脚本会核对专服路径、进程号和启动时间，仅结束本副本。

默认键位可以在服务器专属设置里更改。机库也可通过客户端控制台输入 `.skyduel solo goc` 或 `.skyduel solo s9`。对局内可用 `.skyduel pulse`、`.skyduel boost`、`.skyduel turn`、`.skyduel view` 和 `.skyduel leave`。

**这套启动器只接受本机连接。** 它同时绑定 IPv4 和 IPv6 回环，关闭端口转发、公开列表和查询。两台电脑联机请按上一级插件说明，在另行管理的专服上配置。不要把本机离线配置用于公开服务器。

## 路径和故障排查

默认读取 `D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server`。专服装在其他目录时，在本目录打开 Windows PowerShell，替换下面的安装路径。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Server.ps1 -Action Prepare -Installation "E:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Server.ps1 -Action Start
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Server.ps1 -Action Status
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Server.ps1 -Action Stop
```

如需更改副本位置，在每条命令中都加上相同的 `-Root "E:\SkyDuelLocal"`，第一次使用空目录。双击脚本始终使用默认路径。脚本不修改原始安装、原有服务器的插件或客户端文件。

启动器在显示 READY 前会检查街机模式、等待玩家状态、双栈监听和公开列表关闭状态。如果 28781 被占用，它会保留占用进程并取消启动。若本次启动验证失败，启动器会停止刚创建的副本，保留日志。默认在 `D:\SkyDuel-3b1875b4\latest.txt` 查看最近一次日志目录，先查其中的 `unity.log`。如需更新插件，先停止，替换包内的 `build\SkyDuel.dll`，再启动。

开发测试可在 `Start` 命令末尾加 `-TestPlugin "C:\QA\Smoke.dll"`。仅使用自己信任的 DLL。额外插件放在对应的 `runs\时间戳\qa` 下，只在该次测试时加载。测试后请先执行 `Stop`，再用普通 `Start`。
