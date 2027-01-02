# MotionLabSL 1.5.0 · 游戏内 HUD

[下载 DLL](release/MotionLabSL.dll) · [安装与编译](BUILD_AND_INSTALL.md) · [开发接口](release/API_USAGE.md) · [架构说明](DESIGN.md) · [返回项目总览](../)

面向 LabAPI 1.1.7。检测到 HintServiceMeow 时使用独立图层，其他情况下使用原生 `SendHint`。安装后在游戏控制台使用以下命令预览效果。

| 用途 | 游戏命令 | 浏览器预览 |
| --- | --- | --- |
| 轮回剧场 | `.motion samsara` | [主时间轴](samsara-master-ui.html) · [战甲时间轴](armor-rig-hud-preview.html) |
| 阵营入场 | `.motion entry scientist` | [入场概念](entrance-ui-studio.html) · [角色界面](../b-end/sl-hud-preview.html) |
| SCP 能力与异常道具 | `.motion scp` | [交互预览](../b-end/sl-scp-hud.html) |
| 道具反馈 | `.motion item reload` | [道具预览](../b-end/sl-item-hud.html) |
| 战术 HUD | `.motion test island` | [模拟器](hud-simulator.html) |

[界面录像](../b-end/) · [完整命令与分组](../README.md#仓库里有什么) · [源码](src/) · [编译脚本](build.ps1)
