# MotionLabSL（LabAPI 1.1.7）成品部署与二次编译指南

## 一、已编译成品位置（直接可用）

成品已通过本机 Visual Studio 2022 Roslyn 编译器在 `Release / x64 / net48` 下完成编译（0 警告、0 错误）：
- 插件成品：`release/MotionLabSL.dll`
- 智能提示文档：`release/MotionLabSL.xml`（供其他插件引用时显示中文 API 注释）
- 外部插件对接手册：`release/API_USAGE.md`

---

## 二、依赖核查结果（已全部理顺）

已自动扫描并适配你本机的 SCP:SL 服务端环境：
- **服务端核心**：`D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed\LabApi.dll` (`1.1.7.0`)
- **Hint 框架**：检测到你服务端 `LabAPI\plugins\global\` 中**已安装 `HintServiceMeow-LabAPI.dll` (`5.5.1.0`)**，插件已编译为 **HSM + 原生双模后端**：
  - 检测到 HSM 时自动以独立槽位挂载到 `PlayerDisplay`，与你服里现有的 `RoundHud.dll`、`LastService.dll`、`LeakEvent.dll` 等插件 **零冲突共存**；
  - 换到未安装 HSM 的服务器时自动降级为内置原生 `SendHint` 多图层合成器，不会报 `FileNotFoundException`。
- **额外依赖 DLL**：**0 个**（无需向 `LabAPI\dependencies\` 复制任何文件）。

---

## 三、安装到服务器

1. 复制 `release/MotionLabSL.dll` 到：
   - 全局生效：`%AppData%\SCP Secret Laboratory\LabAPI\plugins\global\MotionLabSL.dll`
   - 或仅 7777 端口生效：`%AppData%\SCP Secret Laboratory\LabAPI\plugins\7777\MotionLabSL.dll`
2. 重启服务端，看到如下日志即加载成功：
   ```text
   [MotionLabSL] v1.5.0 已启用（渲染后端：HintServiceMeow，上限 12 Hz）。
   ```
3. 进服按 `~` 控制台测试所有动效：
   - `.motion test island` / `nuke` / `079` / `ok` / `deny` / `role` / `dmg` / `toast` / `prog`
   - `.motion full` / `minimal` / `off`（玩家随时切换个人动效档位）

## 四套动态面板与混沌入场

在游戏内打开客户端控制台输入命令，再关掉控制台观看。面板只对发出命令的玩家显示。四套面板使用模拟数据，轮播约 36 秒，单套约 60 秒。

| 命令 | 效果 |
| --- | --- |
| `.motion board` | 依次播放澄金资产台、矢量工单席、气浮工段、光晕观测墙 |
| `.motion board assets 1m` | 动态权益与趋势，周期可选 `1w`、`1m`、`3m`、`1y` |
| `.motion board tasks 2` | 实时推进的工单进度，查看编号 `1–4` |
| `.motion board flow 3` | 工位遥测和液位、回流读数，查看工位 `1–5` |
| `.motion board halo ember` | 动态负荷山脊与链路占用，配色可选 `teal` 或 `ember` |
| `.motion board stop` | 关闭动态面板 |
| `.motion chaos` | 预览混沌步枪手的入场简报。也可指定 `conscript`、`marauder`、`repressor` |
| `.motion chaos stop` | 关闭混沌入场简报 |

混沌专属 HUD 会在玩家切换为混沌分裂者时播放约七秒，显示当前兵种、生命值、私频接入进度和阵营指令。自动播放可在插件配置中通过 `enable_chaos_entry` 关闭。

## 六套新增角色入场

科学家、D 级、设施警卫、九尾狐、SCP 实体与 SCP-079 切换角色时自动播放约六秒。可用 `.motion entry scientist|classd|guard|ntf|scp|079` 单独预览，`.motion entry stop` 结束播放。九尾狐会显示实际兵种，异常解封会显示实际 SCP 编号。

将 `enable_faction_entrances` 设为 `false` 可切回原有角色简报。自动角色简报仍由 `enable_role_reveal` 控制。

## SCP 能力与异常道具

进服按 `~` 输入 `.motion scp`，关闭控制台后观看 20 秒轮播。用 `.motion scp stop` 结束。单项命令演示该角色的一种代表效果，预览只播放画面。对局中，LabAPI 的能力事件会向操作者本人发送约 2.5 秒的提示，新的能力事件会替换上一条提示。

| 角色预览 | 对局中的触发条件 | 完整档动效 |
| --- | --- | --- |
| `.motion scp 049` | 复苏、召唤、感知 | 薄荷绿脉搏线 |
| `.motion scp 049-2` | 进食开始或完成 | 双列色块 |
| `.motion scp 079` | 房间或区域断电、访问等级提升 | 二进制字符滚动 |
| `.motion scp 096` | 平静、激化、狂暴、消退 | 红色波形 |
| `.motion scp 106` | 潜行开关、猎手地图 | 光栅消散或聚拢 |
| `.motion scp 173` | 加速状态变化、瞬移 | 对称括号收放 |
| `.motion scp 939` | 专注开关、模仿环境声 | 动态声谱 |
| `.motion scp 3114` | 完成伪装、主动解除或被动暴露 | 镜像斜线 |

角色提示中的波形与色块用于区分角色。道具进度按游戏传入的使用时长计算，完成标记由使用事件确认。

| 道具预览 | 动效 |
| --- | --- |
| `.motion item 500` | 十字从中心展开 |
| `.motion item 207` / `.motion item anti207` | 琥珀色正向流动与冰蓝色反向流动 |
| `.motion item 268` | 紫色光栅渐隐 |
| `.motion item 1853` | 黄绿色节律波 |
| `.motion item 1344` | 玫红光圈合焦 |
| `.motion item 1576` | 青色回声扩散 |

用 `.motion minimal` 保留状态文字和道具读数并减少动态装饰。配置中的 `enable_scp_ability_hud` 控制能力事件提示，`enable_item_action_hud` 控制道具事件提示。两者默认开启。原有的 `.motion entry scp` 用于角色入场，`.motion item scp` 仍可预览 SCP-500。

## 道具操作反馈

| 效果 | 游戏内演示 |
| --- | --- |
| 弹仓扫描和实装弹数反馈 | `.motion item reload` |
| 医疗包分段加号或打断 | `.motion item medkit` / `.motion item cancel` |
| 止痛药脉冲、肾上腺素双轨 | `.motion item pills` / `.motion item adrenaline` |
| 糖果与异常道具 | `.motion item candy` / `.motion item scp` |
| 投出、抛硬币、检视门禁卡 | `.motion item throw` / `.motion item coin` / `.motion item card` |
| 手电和无线电状态 | `.motion item light` / `.motion item radio` |

`.motion item stop` 关闭当前提示。将 `enable_item_action_hud` 设为 `false` 可关闭自动显示，演示命令仍可使用。入场及面板期间仍可收到道具提示，轮回剧场期间由剧场占用 HUD。

换弹、打药的读条与设备通知可以同时显示。精简档位保留读数、完成和中断状态，并减少扫描、脉冲和即时提示的跳动。

---

## 四、后续修改代码后如何一键重新编译

在本目录执行一条命令即可重新产出 `release/MotionLabSL.dll` 与 `release/MotionLabSL.xml`：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
