# 云上交锋 · SL 15.0 测试版

**适用官方 Northwood.LabAPI 2.0.0-beta.1 对应的 15.0 专服。** 插件已单独编译，规则与会话离线测试通过。当前没有可启动的 15.0 专服，尚未验证此 Beta 宿主加载、玩家接入和真实画面。请先放到匹配版本的独立测试服。此包不包含 14 版的入场插件、客户端改动或服务器本体。

**安装前检查**　打开 Windows PowerShell，在本包根目录将下面的路径换为 15.0 专服的 Managed 目录。检查器只读取文件，不修改服务器。

```powershell
.\Check-Host.ps1 -Managed 'D:\SL15\SCPSL_Data\Managed'
```

通过代表关键文件和版本满足基本条件。启动后还要确认 `[SkyDuel] Ready`、控制台命令、按键、机体位置和退出清理。此版用 LabAPI 2 的事件、命令加载器与物件接口，直接引用官方 LabAPI 2.0.0.0、UnityEngine.CoreModule 和 CommandSystem.Core。游戏类型在运行时由专服的 Northwood.SCPSL 提供，包含角色、权限、效果、按键和物件枚举。若宿主改动了按键接口，检查服务器日志并尝试下方备用命令。请勿将 14 的游戏程序集或 LabApi.dll 放入 15 服。

重编时可给 build.ps1 传入 `-LabApi '路径\LabApi.dll'`。默认检查目标服的 LabAPI 2，找不到时使用本机 NuGet 缓存中的 2.0.0-beta.1。只有专服本身能提供完整的 15.0 运行环境。

## 在专服上安装

1. 停止目标测试服。若已经安装旧版 SkyDuel，先把旧 DLL 备份到插件目录以外的位置。解压本包，只把 `build/SkyDuel.dll` 复制到对应端口的 LabAPI 插件目录。请勿同时加载两个版本。
2. Windows 默认目录为 `%APPDATA%\SCP Secret Laboratory\LabAPI\plugins\<端口>`。自定义目录的服务器请使用实际 LabAPI 根目录。插件装在服务器端，客户端只需与服务端版本匹配。
3. **独立空战服**可以把本包 `Arcade/config.yml` 复制到 `LabAPI/configs/<端口>/SkyDuel/config.yml`。保留已有其他配置时，只改 `arcade_server: true`。插件会在有玩家加入时开始并锁定回合，把加入者设为 D 级人员，显示选机菜单。此模式用于专门的空战服。推荐上限两人，关掉空战测试服的 AFK 踢出计时，游戏机位会保持原地。
4. **普通剧情服**请保留默认的 `arcade_server: false`。插件不会接管回合或统一更换角色。由有玩家管理权限的管理员在游戏内 RA 发起对局。
5. 启动服务器，检查日志里的 `[SkyDuel] Ready`、街机开关和按键注册情况。升级后完整重启一次。进入对局前应是存活且能自由移动的人类角色，手中不拿物品，并关闭穿墙飞行。

## 选机与邀请

- 独立空战服的选机菜单里，按 **J** 选择自由之鸟，按 **K** 选择女武神，立即和电脑对战。客户端控制台也能输入 `.skyduel solo goc` 或 `.skyduel solo s9`。
- 两人在同一个空战服中，发起人按 **V** 邀请另一名就绪玩家，自己驾驶自由之鸟。受邀者在 30 秒内按 **V** 接受，或按退格拒绝。想自己驾驶女武神，发起人输入 `.skyduel vs s9`。只能同时运行一局。
- 普通服在游戏内 RA 输入 `skyduel solo goc` 或 `skyduel solo s9`。双人时输入 `skyduel invite 7 goc`，把 7 换成另一名玩家的数字 ID。对方按 V 或在客户端控制台输入 `.skyduel join`。管理员可用 `skyduel status` 查看状态、`skyduel stop` 终止。
- 客户端命令开头有英文句点。按键可以在服务器专属设置里重新绑定，HUD 文字显示默认键。若与其他插件的提示冲突，先在只有此插件的测试服试飞。

## 如何打完一局

蓝白色是自由之鸟，深灰色是女武神。倒计时 3 秒后转动鼠标，机头会逐渐追上视线。把机首的小折线对准对方的光框，充能条约 1.15 秒填满。**框变绿后按鼠标左键释放脉冲**，命中扣对方一格护盾，之后冷却 3.2 秒。只跟随不会自动得分。每边有 5 格护盾，先耗尽的一方落败，90 秒时剩余护盾多的一方赢，同分或同时耗尽判平局。

| 默认输入 | 游戏效果 | 客户端控制台备用命令 |
| --- | --- | --- |
| 鼠标 | 调整航向与俯仰，画面下方提示追逐方向 | |
| 鼠标左键 | 满格后释放脉冲 | `.skyduel pulse` |
| J | 翻滚冲刺，短暂闪避并打断对手充能 | `.skyduel boost` |
| K | 减速盘旋，加快转向 | `.skyduel turn` |
| V | 交替使用跟拍、座舱视角 | `.skyduel view` |
| 退格 | 退出对局或取消邀请 | `.skyduel leave` |

J 和 K 共用 6 秒恢复时间。紫色框表示闪避，红色提示代表威胁或受击。快到边界时会自动返场。玩法只结算虚拟护盾，结束后尝试恢复角色原来的位置、朝向、重力和保护状态。两套场景由 SL 原生几何体和灯光组成，合计约 330 个网络物件。模拟以 60 Hz 运行，场景最高约 30 Hz。客户端画面与网络负载应在测试服确认。

## 源码和署名

包内含可修改的 C# 源码与测试。仅运行规则和会话测试可在 Windows PowerShell 中执行 `.\build.ps1 -TestOnly`。完整重编可用 `.\build.ps1 -Managed '你的专服\SCPSL_Data\Managed' -Csc '你的 Roslyn\csc.exe'`。构建会在 build 里生成测试程序，服务器只需 SkyDuel.dll。

GOC ST-1781 出自 MarcusLCrassus 的 [LTE-1004-Caliburn-Velveteen](https://scp-wiki.wikidot.com/lte-1004-caliburn-velveteen)，Sigma-9 参见 [Task Forces](https://scp-wiki.wikidot.com/task-forces)。衍生设定采用 [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/)。机体、光环、飞行、充能与比赛由本项目设计，使用 Northwood 的 [LabAPI](https://github.com/northwood-studios/LabAPI)。
