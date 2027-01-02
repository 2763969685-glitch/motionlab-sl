# MotionLab SL

《SCP：秘密实验室》的服务端插件、入场动画与原生 HUD，另有三维模型、离线游戏和网页动效。

[定点演出与环境](#定点演出与环境) · [入场与字幕](#入场与字幕) · [装备与外观](#装备与外观) · [玩法与增援](#玩法与增援) · [界面与网页动效](#界面与网页动效) · [模型与游戏](#模型与游戏)

**[天衡 · 悬钟 11.0.0](scpsl-meridian/)**　[安装包](https://github.com/2763969685-glitch/motionlab-sl/releases/download/meridian-v11.0.0/Meridian-11.0.0.zip) · [DLL](https://github.com/2763969685-glitch/motionlab-sl/releases/download/meridian-v11.0.0/Meridian.dll) · [16 秒实机](https://github.com/2763969685-glitch/motionlab-sl/releases/download/meridian-v11.0.0/Meridian.mp4) · [网络实测](scpsl-meridian/benchmark/实测说明.md) · [全部附件](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/meridian-v11.0.0)

[查看各项目的实测与构建资料](docs/) · [HUD 安装指南](scpsl-motion-plugin/BUILD_AND_INSTALL.md) · [网页展示总览](ui-showcase-hub.html)

按游戏版本选择安装包。标为 SL 15 测试版的构建请先查看项目说明与已验证范围。

## 定点演出与环境

| 项目 | 版本或类型 | 下载与预览 |
| --- | --- | --- |
| [天衡 · 悬钟](scpsl-meridian/) | 11.0.0 | [安装包](scpsl-meridian/release/Meridian-11.0.0.zip) · [三机位实录](https://github.com/2763969685-glitch/motionlab-sl/releases/download/meridian-v11.0.0/Meridian.mp4) · [40 连接实测](scpsl-meridian/benchmark/实测说明.md) |
| [猩红之子](scpsl-scarlet-scion/) | 7.2.2 | [猩红版](scpsl-scarlet-scion/release/ScarletScion-7.2.2-Red.zip) · [黑金版](scpsl-scarlet-scion/release/ScarletScion-7.2.2-Gold.zip) · [实测报告](scpsl-scarlet-scion/实测报告.md) |
| [紫色旋涡门](scpsl-violet-gate/) | 1.2.0 | [DLL](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.2.0/VioletGate.dll) · [实机录像](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.2.0/VioletGate-SL.mp4) · [40 连接测试](scpsl-violet-gate/Load-40.md) |
| [迟雨](scpsl-rain-control/) | 1.0.1 | [雨幕预览](scpsl-rain-control/preview/index.html) · [DLL](scpsl-rain-control/release/RainControl.dll) |

## 入场与字幕

| 项目 | 版本或类型 | 下载与预览 |
| --- | --- | --- |
| [九尾狐增援](scpsl-ntf-drop-intro/) | 3.0.0 | [4K 预演](https://github.com/2763969685-glitch/motionlab-sl/releases/download/ntf-drop-intro-v3.0.0/NtfDrop_Impact_4K.mp4) · [SL 15 测试版](https://github.com/2763969685-glitch/motionlab-sl/releases/download/ntf-drop-intro-v3.0.0/NtfDropIntro-3.0.0-test.zip) · [完整包](https://github.com/2763969685-glitch/motionlab-sl/releases/download/ntf-drop-intro-v3.0.0/NtfDropIntro-3.0.0-complete.zip) · [发行说明](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/ntf-drop-intro-v3.0.0) |
| [破晓航线](scpsl-daybreak/) | 1.1.0 | [3D 查看器](scpsl-daybreak/release/Daybreak.html) · [成片](scpsl-daybreak/release/Daybreak.mp4) · [DLL](scpsl-daybreak/release/Daybreak.dll) |
| [回响 07](scpsl-echo-entry/) | 3.0.1 | [DLL](scpsl-echo-entry/release/EchoEntry.dll) · [配置](scpsl-echo-entry/config.yml) |
| [雾港](scpsl-fog-harbor/) | 1.2.1 | [DLL](scpsl-fog-harbor/release/TandemEntry.dll) · [配置](scpsl-fog-harbor/config.yml) |
| [绝对保密](scpsl-classified-entry/) | 1.0.0 | [3D 与带宽预览](scpsl-classified-entry/release/ClassifiedEntry.html) · [GLB](scpsl-classified-entry/release/scp_sl_containment_room_opt.glb) · [DLL](scpsl-classified-entry/release/ClassifiedEntry.dll) |
| [猩红培养舱](scpsl-crimson-vat/) | 1.0.0 | [3D 与带宽预览](scpsl-crimson-vat/release/CrimsonVat.html) · [GLB](scpsl-crimson-vat/release/crimson_vat_opt.glb) · [DLL](scpsl-crimson-vat/release/CrimsonVat.dll) |
| [GocLive](scpsl-goc-entry/) | 2.0 | [无配乐版 DLL](scpsl-goc-entry/plugin/GocLive.dll) · [实测报告](scpsl-goc-entry/Report.md) |
| [Night Winter](scpsl-goc-nightwinter/) | V18 | [静音版](scpsl-goc-nightwinter/release/GOC-NightWinter-V18-Silent.zip) · [实测报告](scpsl-goc-nightwinter/Report.md) |
| [余像 · 入场字幕](scpsl-afterimage/) | 1.2.1 | [DLL](scpsl-afterimage/release/Afterimage.dll) · [金色录像](scpsl-afterimage/release/Afterimage-Gold-SL.mp4) · [蓝绿录像](scpsl-afterimage/release/Afterimage-SL.mp4) · [40 连接测试](scpsl-afterimage/benchmark/1.2.1/) |

> **避免自动入场冲突**　猩红培养舱、绝对保密、破晓航线、回响 07 和雾港均接管九尾狐增援。同一服务器只为其中一个开启 `auto_play`。

## 装备与外观

| 项目 | 版本或类型 | 下载与预览 |
| --- | --- | --- |
| [UIU 与 MOOT 穿戴](scpsl-uiu-wear/) | 1.0.0 | [完整包](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-Full.zip) · [SL 14](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-SL14.zip) · [SL 15 测试版](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-SL15.zip) · [模型与动作](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-Models.zip) · [实录](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-SL14.mp4) · [发行说明](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/uiu-wear-v1.0.0) |
| [苍白之马 · GOC 09](scpsl-goc-armor-15/) | 1.22.0 | [SL 15 安装包](scpsl-goc-armor-15/release/GOC-09-Blocks-SL15.zip) · [离线查看器](scpsl-goc-armor-15/release/GocArmor15.html) |
| [四筒夜视仪](scpsl-nocturne/) | 1.10.1 | [Nocturne](scpsl-nocturne/release/Nocturne.dll) · [Vesper](scpsl-nocturne/release/Vesper.dll) · [换镜录像](scpsl-nocturne/release/Optics-50.mp4) · [50 人测试](scpsl-nocturne/benchmark/1.10.1/COMPARE.md) |
| [SCP-049 夜巡医师](scpsl-049-nightwatch/) | 1.12.1 | [外观预览](scpsl-049-nightwatch/refs/skin-fit-v121.png) · [DLL](scpsl-049-nightwatch/release/Scp049Skin.dll) |

## 玩法与增援

| 项目 | 版本或类型 | 下载与预览 |
| --- | --- | --- |
| [GOC 急袭小组](scpsl-goc-squad/) | 5.0.0 | [安装包](scpsl-goc-squad/release/GOC-Squad-5.0.0.zip) · [实测报告](scpsl-goc-squad/Report.md) |
| [云上交锋 · 双机对战](scpsl-skyduel/) | 2.4 | [SL 14.2.9](scpsl-skyduel/release/SkyDuel_SL_14.2.9.zip) · [SL 15.0 Beta](scpsl-skyduel/release/SkyDuel_SL_15.0-Beta.zip) |
| [SkyFleet · 07 号转运站](scpsl-skyfleet/) | 3.9.0 | [SL 14.2.9](scpsl-skyfleet/release/SkyFleet_3.9.0_SL_14.2.9.zip) · [SL 15.0 Beta](scpsl-skyfleet/release/SkyFleet_3.9.0_SL_15.0-Beta.zip) · [同步测试](scpsl-skyfleet/QA/Network390/) |

## 界面与网页动效

| 项目 | 版本或类型 | 下载与预览 |
| --- | --- | --- |
| [MotionLabSL · 游戏 HUD](scpsl-motion-plugin/) | 1.5.0 | [DLL](scpsl-motion-plugin/release/MotionLabSL.dll) · [安装](scpsl-motion-plugin/BUILD_AND_INSTALL.md) · [开发接口](scpsl-motion-plugin/release/API_USAGE.md) |
| [HUD 与后台预览](b-end/) | 交互演示 | [阵营](b-end/sl-hud-preview.html) · [异常道具](b-end/sl-scp-hud.html) · [战术道具](b-end/sl-item-hud.html) · [后台](b-end/studio.html) |
| [网页动效库](motion-kit/) | 36 个微动效 | [动效总览](index.html) · [单页预览](inline-preview.html) · [设计指南](AI_UI_MOTION_GUIDE.md) |

## 模型与游戏

| 项目 | 版本或类型 | 下载与预览 |
| --- | --- | --- |
| [轮回 · ORBITAL-07](scpsl-orbital07-showcase/) | 1.1.1 | [3D 查看器](scpsl-orbital07-showcase/Viewer/Orbital07.html) · [分离动画](scpsl-orbital07-showcase/POD-01.mp4) · [SL 14 DLL](scpsl-orbital07-showcase/release/Orbital07_SL14.dll) |
| [收容协议](games/scp-containment-protocol/) | 离线互动档案 | [单文件网页](https://github.com/2763969685-glitch/motionlab-sl/raw/refs/heads/main/games/scp-containment-protocol/SCP-Archive.html) · [开场动画](games/scp-containment-protocol/SCP-Opening.mp4) · [源码包](https://github.com/2763969685-glitch/motionlab-sl/raw/refs/heads/main/games/scp-containment-protocol/SCP-Source.zip) |

## 仓库里有什么

[MotionLabSL 指令与分组](scpsl-motion-plugin/) · [游戏界面演示视频](b-end/) · [离线游戏目录](games/) · [网页组件与样例](motion-kit/)

<details>
<summary>展开 MotionLabSL 指令、HUD 对照表和 36 个网页微动效分组</summary>

游戏内 HUD 插件是 **MotionLabSL v1.5.0**（基于 LabAPI 1.1.7 编译）。检测到 HintServiceMeow 时使用独立图层，否则使用原生 `SendHint`。

[SCP 能力与异常道具预览](b-end/sl-scp-hud.html) · [48 秒演示视频](b-end/sl-scp-hud.mp4)

[游戏内 HUD 交互预览](b-end/sl-hud-preview.html) · [对比演示视频](b-end/sl-hud-preview.mp4) · [下载插件 DLL](scpsl-motion-plugin/release/MotionLabSL.dll)

[道具 HUD 交互预览](b-end/sl-item-hud.html) · [道具动效演示](b-end/sl-item-hud.mp4)

总览页（浏览器打开即可切换四套系列）：[`ui-showcase-hub.html`](ui-showcase-hub.html)

| 系列 | 编号 | 内容 | 从这里看 |
| --- | --- | --- | --- |
| SAMSARA | `SM-01`–`SM-05` | 轮回 49 秒剧场 HUD：神经唤醒、战甲装配、气密自检、轨道投放、大气再入 | [`samsara-master-ui.html`](scpsl-motion-plugin/samsara-master-ui.html) |
| ENTRANCE | `EN-A`–`EN-D` | 阵营入场：机密档案、战术空降、异常故障、宽银幕极简 | [`entrance-ui-studio.html`](scpsl-motion-plugin/entrance-ui-studio.html) |
| FACTION HUD | 7 套 | 混沌私频、科学家档案、D 级撤离、设施警卫、九尾狐部署、异常解封、079 终端 | [`sl-hud-preview.html`](b-end/sl-hud-preview.html) |
| SCP HUD | 8 个角色、7 种道具 | 能力触发、状态变化与异常道具使用反馈 | [`sl-scp-hud.html`](b-end/sl-scp-hud.html) |
| TACTICAL | `HUD-01`–`HUD-06` | 日常实战：灵动岛、门禁扫描、角色简报、残影血条、堆叠通知、技能读条 | [`hud-simulator.html`](scpsl-motion-plugin/hud-simulator.html) |
| WEB-MOTION | `WM-01`–`WM-06` | 36 个网页微动效，外加零依赖 `motion-kit` | [`index.html`](index.html) |
| B-END | `BE-01`–`BE-04` | 深色后台四席：资产、工单、气浮工艺、观测墙 | [`b-end/studio.html`](b-end/studio.html) |

战甲时间轴对齐预览：[`armor-rig-hud-preview.html`](scpsl-motion-plugin/armor-rig-hud-preview.html)

## SCP 能力与异常道具

打开游戏控制台输入 `.motion scp` 可轮播 8 个角色的能力提示。单项预览可用 `.motion scp 096` 或 `.motion item 268`。预览只对本人显示。完整命令和事件列表见 [安装指南](scpsl-motion-plugin/BUILD_AND_INSTALL.md#scp-能力与异常道具)。

下载 [单文件预览页](b-end/sl-scp-hud.html) 后用浏览器打开，可以切换完整和精简档、逐帧拖动、放大 HUD 和复制命令。页面使用插件输出帧与原创模拟场景。

## SAMSARA · 轮回剧场

双侧 HUD，屏幕中心留给 3D。配色锁定青 / 战甲蓝 / 陶瓷白 / 钛灰。

| 编号 | 名称 | 时间 |
| --- | --- | --- |
| `SM-01` | 突触神经唤醒 Neural Boot | 0.0–2.5s |
| `SM-02` | 战甲装配与电弧点火 Armor Assembly & Weld | 2.5–21.8s |
| `SM-03` | 面罩气密自检 Hermetic Visor Check | 21.8–30.7s |
| `SM-04` | 轨道空间站与投放 POD-01 & ORBITAL-07 | 30.7–38.5s |
| `SM-05` | 大气再入黑障与触地白光 Atmospheric Drop & P.E.C. | 38.5–49.3s |

词库与跨插件对接：[`SAMSARA_UI_SPEC.md`](scpsl-motion-plugin/SAMSARA_UI_SPEC.md)

## 游戏内阵营入场

角色切换时自动播放。也可以打开游戏控制台输入下列命令，关闭控制台后观看。

| 界面 | 画面与动效 | 预览命令 |
| --- | --- | --- |
| 混沌私频 | 橄榄绿双侧目镜，私频加载和生命值 | `.motion chaos` |
| 科研人员档案 | 冰青左栏，凭证扫描与逐字撤离指令 | `.motion entry scientist` |
| D 级撤离 | 琥珀色底部印章，两段任务接续 | `.motion entry classd` |
| 安保护送清单 | 翠绿右栏，三条清单错峰亮起 | `.motion entry guard` |
| 九尾狐部署 | 冷蓝校准横线，左右两侧分发任务 | `.motion entry ntf` |
| 异常解封 | 猩红告警，档案编号解码锁定 | `.motion entry scp` |
| SCP-079 终端 | 荧绿启动进度，状态由 BOOT 切到 READY | `.motion entry 079` |

四套动态后台也可在游戏内用 `.motion board` 轮播。后台读数使用模拟遥测。完整参数见 [安装指南](scpsl-motion-plugin/BUILD_AND_INSTALL.md)。

`.motion minimal` 会降低 HUD 更新频率。六套角色入场采用固定位置，科学家的指令和 SCP 的实体编号直接显示。

## ENTRANCE · 网页入场概念

| 编号 | 名称 | 适合 |
| --- | --- | --- |
| `EN-A` | 机密档案解封 Classified Dossier | 科学家 / 警卫 / D 级 |
| `EN-B` | 特遣队战术空降 MTF Tactical Drop | 九尾狐 / 混沌 |
| `EN-C` | 异常失效故障态 Containment Glitch | SCP |
| `EN-D` | 宽银幕极简大字 Widescreen Minimal | 全阵营电影风 |

## TACTICAL · 日常 HUD

使用道具时自动显示反馈，覆盖换弹、医疗包、止痛药、肾上腺素、SCP 糖果和异常道具，以及投掷、手电、无线电、抛硬币和检视门禁卡。输入 `.motion item reload`、`.motion item medkit` 或 `.motion item cancel` 可以预览完成及中断效果。

| 编号 | 名称 | 进服测试 |
| --- | --- | --- |
| `HUD-01` | 顶部物理灵动岛 | `.motion test island` / `nuke` / `079` |
| `HUD-02` | 门禁生物扫描 | `.motion test ok` / `deny` |
| `HUD-03` | 角色解码简报 | `.motion test role` |
| `HUD-04` | 战术残影血条 | `.motion test dmg` |
| `HUD-05` | 右侧堆叠通知 | `.motion test toast` |
| `HUD-06` | 通用技能读条 | `.motion test prog` |

剧场连播：`.motion samsara`，或 `visor` / `orbital` / `drop`。档位：`.motion full` / `minimal` / `off`。

其他插件通过 `MotionLabApi` 调用。用法见 [`API_USAGE.md`](scpsl-motion-plugin/release/API_USAGE.md)。

## WEB-MOTION · 36 个微动效

| 编号 | 分组 |
| --- | --- |
| `WM-01` | 按钮触控 01–06 |
| `WM-02` | 灵动形态 07–12 |
| `WM-03` | AI 与前沿 13–18 |
| `WM-04` | 数据物理 19–24 |
| `WM-05` | 表单微细节 25–30 |
| `WM-06` | 导航与氛围 31–36 |

可复用套件在 [`motion-kit/`](motion-kit/)。工具与提示词见 [`AI_UI_MOTION_GUIDE.md`](AI_UI_MOTION_GUIDE.md)。

## 放进服务器

成品：[`scpsl-motion-plugin/release/MotionLabSL.dll`](scpsl-motion-plugin/release/MotionLabSL.dll)

放到 `LabAPI/plugins/global/`，重启服务端。编译与安装步骤见 [`BUILD_AND_INSTALL.md`](scpsl-motion-plugin/BUILD_AND_INSTALL.md)。架构说明见 [`DESIGN.md`](scpsl-motion-plugin/DESIGN.md)。

</details>
