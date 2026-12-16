# SkyFleet 3.9.0 · 07 号转运站

SCP:SL 独立多人空战插件。两支编队在 90 秒内争夺空域。八架专机分为战斗、侦察、防护和支援四类，支持单人练习和多人自动分队。参赛者投票选择晴昼或雨夜。

| 专服版本 | 安装包 | 依赖与说明 |
| --- | --- | --- |
| 14.2.9 | [下载 14.2.9 插件和大厅地图](release/SkyFleet_3.9.0_SL_14.2.9.zip) | LabAPI 1.1.7、ProjectMER 2026.7.6.1、Harmony · [操作与配置](SLFleet/README.md) |
| 15.0.0 Public Beta 1 | [下载 15.0 Beta 插件](release/SkyFleet_3.9.0_SL_15.0-Beta.zip) | LabAPI 2.0.0，大厅内嵌 · [操作与配置](SkyFleet15/README.md) |

[安装包 SHA-256](release/SHA256SUMS.txt) · [八架专机效果图](SLFleet/Preview/) · [选机和仪表演示](SLFleet/Pilots.html) · [试飞回放](SLFleet/Flight.html)

网页演示可下载 HTML 后在本地打开。游戏内使用原版客户端的场景图元和提示系统。

![GOC 游隼机型展示](SLFleet/Preview/SkyG01_hero.png)

## 3.9.0 多人同步

16 个模拟机位在晴昼和雨夜各飞行 8 秒，场景数据每席平均从 11.18 降到 5.16 KiB/s。超过 8 名玩家时，巡航画面按 12 Hz 更新，跟踪、加速和脉冲反馈按 15 Hz 更新。对局判定保持 60 Hz。机位分批加载，正常结算时先归还角色控制，再分帧回收模型。

[测试方法、原始数据与校验脚本](QA/Network390/) · [场景和 HUD 分项](QA/Network390/comparison.csv) · [八架机型的网格估算](QA/Network390/meshes.csv)

## 首次部署

此模式接管玩家出生、位置和回合流程。请使用独立空战服，保留该服原有的认证和网络配置。停服并备份已有配置后，再解压匹配版本的安装包。

1. 把同一安装包内的 `FleetPreview.dll`、`RainControl.dll` 放入该端口的 LabAPI 插件目录。避免与独立版 RainControl、旧版 SkyDuel 或另一套 07 大厅同时加载。
2. **仅 14.2.9** 需要另装 ProjectMER 和 Harmony。将安装包中 `ProjectMER/Maps` 及 `ProjectMER/Schematics` 的内容合并到 ProjectMER 对应资源目录。把 `"load:TransitQueue"` 加入该端口 ProjectMER 配置的 `on_waiting_for_players` 列表，确认大厅只加载一次。
3. 在专服启动参数中添加 `-skyfleet -fleetcheck`。日志出现 `[Fleet] WEATHER PASS` 和 `[Fleet] PASS` 后，使用匹配版本的客户端连接。
4. 在大厅用 A / D 或准星选择专机，L 切换天气票，跳跃或 R 准备。按键由各客户端保存。首次使用时如快捷键未生效，可在「服务器专属设置」中绑定或使用按钮和 `.fleet help`。

## 本版锁定与飞行

- 用屏幕准星跟住当前黄框目标，按 V 切换关注。蓝框下方五格显示充能，变绿后点一次左键。提前按下不会排队，长按不会连发。
- 晴昼充满需要 1.15 秒，雨夜需要 0.65 秒。轻微偏离会保留最多 0.2 秒进度。方向箭头指向视野外的目标，雨夜超过 205 米视距后隐藏框和箭头。
- W / S 调速，A / D 横移，J 翻滚，K 急转，R 或潜行使用专机技能。雨夜的龙卷风会移动，连续进入风区每满 5 秒扣一格护盾。

## 构建和校验

两个版本共用 [飞行逻辑](SLFleet/Local/Flight/) 和 [语音](SLFleet/Local/Voices/)。请保留本目录的相对结构。使用 Windows PowerShell，从本目录运行对应命令，按需调整专服 Managed 和 Roslyn 路径。

```powershell
$csc = 'D:\VS2022BT\MSBuild\Current\Bin\Roslyn\csc.exe'
.\SLFleet\Local\build.ps1 -Managed 'D:\SL14\SCPSL_Data\Managed' -Csc $csc
.\SkyFleet15\build.ps1 -Managed 'D:\SL15\SCPSL_Data\Managed' -Csc $csc
.\QA\Vortex\check.ps1 -Csc $csc
```

两版都通过了本地专服模拟玩家连续两局、32 席分组和回收测试。覆盖准星与目标框对齐、加速拉远、屏外箭头、雨幕隐藏、手动释放和长按去重。真人客户端的视觉效果、延迟和公网负载仍需实测。整队入场和胜利演出尚未接入。
