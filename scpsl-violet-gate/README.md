# VioletGate 1.1.0

这是《SCP：秘密实验室》的 LabAPI 1.1.7 服务端视觉插件。旋涡和门框都可以穿过，不会改变玩家坐标。无需安装客户端模组。已在 SL 14.2.9 隔离环境中完成画面复测和 40 连接压测。

[插件 DLL](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.1.0/VioletGate.dll) · [使用说明和源码包](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.1.0/VioletGate-1.1.0.zip) · [实机录像](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.1.0/VioletGate-SL.mp4) · [发布页](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/violet-gate-v1.1.0)

![SL 游戏内的紫色旋涡门](preview/gate.png)

## 40 人离线测试

[完整压力测试报告](Load-40.md) · [匿名采样明细](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.1.0/Load-40-Details.zip)

使用一个无画面的 SL 原生客户端和 39 个协议客户端，运行时人数与上限均为 40。两次全员在门前时，服务器平均上行 294.78 kB/s，比同机位无门时多 18.56 kB/s。工作集相差约 0.60 MiB，私有提交内存相差约 1.16 MiB。这些是整个服务器进程的观测差值。

全员同时回到门前时，约 1 秒的上行峰值达到 9.73 Mbps。建议入场时只生成一次，结束后清除。压测未模拟语音、实战和公网延迟，录像来自单独的图形客户端。

## 使用

1. 从压缩包取出 VioletGate.dll，放到开服账号的 `%APPDATA%\SCP Secret Laboratory\LabAPI\plugins\<端口>\`。使用 7777 端口时，最后一层目录就是 7777。如果之前装过旧版，先在停服状态下备份旧版，再替换同名 DLL。不要同时加载两份。
2. 启动测试服。用拥有 FacilityManagement 权限的第一人称角色，在地面平坦、前方有足够空间的位置打开 Remote Admin 的文本控制台。
3. 执行 `vportal` 在面前 3 米生成一扇带框的门。用 `vportal panel` 生成只有门面和灯光的版本。用 `vportal off` 清除。
4. `vportal light 80` 加强门两边的环境光，`vportal light 20` 调暗。允许 0 到 80 的整数，默认 48。该命令只调灯光，不改旋涡本身的色表。重新生成时恢复默认亮度。

每次生成会替换上一扇。回合重启或卸载插件时自动清理。门洞设计尺寸约为宽 2.2 米、高 2.7 米。中心比角色坐标高 0.4 米。命令没有检测地形、墙体和天花板。要移除插件，停服后移走 DLL 即可。

## 画面和带宽

- 首次生成时计算 72 × 88 的图案，以后复用同一份模板。图案使用 24 个颜色槽。实测单个 TextToy 的两侧都能看见图案。门面每次更新把首色移到末尾，目标每秒 10 步。实际间隔由服务器调度和网络同步决定。游戏渲染帧率和纹路每秒更新次数不同。
- 28 米内的第一人称角色会接收门的数据。已显示的玩家到 36 米外才取消订阅，减少在边界反复加载。观战跟随当前观战目标。有观察者时每两个动画步检查一次距离，无人时每半秒检查一次，不检测墙体。远距离或特殊视角可能看不到门。
- 灯光放在门前和门后，固定强度，不产生逐帧灯光消息。没有观察者时暂停颜色更新。只显示玩家对面的无碰撞底板，防止场景透出。离门面所在平面 1.15 米内会暂时隐藏底板，减少穿越时的遮挡。这时仍有可能看见背景。玩家重新进入可见范围时会重新下载门面的完整图案。
- 成本随附近玩家数增长。降低 PortalPattern.cs 里的 Width 和 Height 会减少客户端文字排版工作及进入范围时的下载量。加大 FrameSeconds 能降低持续同步频率。调整后请针对目标版本复测。不要把全服同步频率改低来处理一扇门。
- 查看源码中的 PortalPattern.Phase 和 Palette 修改纹路与配色。Gate.Show 设置摆放、灯光和门框。离线测试只需使用安装包的 DLL。源码复编在 Windows PowerShell 5.1 运行 `powershell.exe -NoProfile -File .\BuildAndCheck.ps1 -Managed '你的服务端目录\SCPSL_Data\Managed'`。编译脚本会校验格式化结果和分批传输后的调色板顺序。

[LabAPI 文本接口](https://github.com/northwood-studios/LabAPI/blob/master/LabApi/Features/Wrappers/AdminToys/TextToy.cs) · [社区像素图示例](https://github.com/NanoBunTV/SCPSL-TextToyImages)
