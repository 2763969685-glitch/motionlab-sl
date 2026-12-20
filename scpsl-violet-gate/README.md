# VioletGate 1.2.0

《SCP：秘密实验室》服务端旋涡门特效。可以穿过，玩家坐标不变。使用 SL 14.2.9、LabAPI 1.1.7 在本机离线环境中验证。无需客户端模组。

[插件 DLL](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.2.0/VioletGate.dll) · [完整压缩包](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.2.0/VioletGate-1.2.0.zip) · [实机录像](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.2.0/VioletGate-SL.mp4) · [发布页](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/violet-gate-v1.2.0)

![单人离线实录中的紫色旋涡门](preview/gate.png)

## 这次改动

40 个网络连接同时加载时，七次事件的 100 毫秒发送量峰值中位数从 953.1 kB 降至 80.5 kB，下降 91.6%。1 秒上行峰值中位数从 9.77 Mbps 降至 5.49 Mbps，下降 43.8%。统计包含游戏基础流量。

开门者优先，随后按当前距离分批加载。七次测试中，服务器让 40 人全部订阅的中位用时为 2.48 秒，最长为 2.86 秒。建议把这段时间留在入场动作之前。

一个客户端一次收到完整门面、门框、灯光和当前方向的背板。服务器每次重新检查位置与观战目标，按每秒约 16 人安排新观察者。已经看到门的玩家照常播放，移出范围和切换背板无需排队。服务器短暂停顿后不会集中补发。

旋转动画沿用同一份 72 × 88 网格。实测稳定期门面单条状态消息最大 60 字节。所有人远离后暂停动画。服务端只同步颜色变化，客户端仍需更新文字网格。

[40 人压力测试报告](Load-40.md) · [匿名数据](https://github.com/2763969685-glitch/motionlab-sl/releases/download/violet-gate-v1.2.0/Load-40-Details.zip) · [1.1.0 对照版本](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/violet-gate-v1.1.0)

## 使用

1. 从压缩包取出 VioletGate.dll，放到开服账号的 `%APPDATA%\SCP Secret Laboratory\LabAPI\plugins\<端口>\`。使用 7777 端口时，最后一层目录就是 7777。如果之前装过旧版，先在停服状态下备份旧版，再替换同名 DLL。不要同时加载两份。
2. 启动测试服。用拥有 FacilityManagement 权限的第一人称角色，在地面平坦、前方有足够空间的位置打开 Remote Admin 的文本控制台。
3. 执行 `vportal` 在面前 3 米生成一扇带框的门。用 `vportal panel` 生成只有门面和灯光的版本。用 `vportal off` 清除。
4. `vportal light 80` 加强门两边的环境光，`vportal light 20` 调暗。允许 0 到 80 的整数，默认 48。该命令只调灯光，不改旋涡本身的色表。重新生成时恢复默认亮度。

每次生成会替换上一扇。回合重启或卸载插件时自动清理。门洞设计尺寸约为宽 2.2 米、高 2.7 米。中心比角色坐标高 0.4 米。命令没有检测地形、墙体和天花板。要移除插件，停服后移走 DLL 即可。

## 画面和带宽

- 首次生成时计算 72 × 88 的图案，以后复用同一份模板。图案使用 24 个颜色槽。实测单个 TextToy 的两侧都能看见图案。门面每次更新把首色移到末尾，目标每秒 10 步。实际间隔由服务器调度和网络同步决定。游戏渲染帧率和纹路每秒更新次数不同。
- 28 米内的第一人称角色会接收门的数据。已显示的玩家到 36 米外才取消订阅，减少在边界反复加载。观战跟随当前观战目标。有等待者时每次准入前重新检查距离，稳定后约每 0.2 秒检查一次，无人时约每半秒检查一次，不检测墙体。远距离或特殊视角可能看不到门。
- 灯光放在门前和门后，固定强度，不产生逐帧灯光消息。没有观察者时暂停颜色更新。只显示玩家对面的无碰撞底板，防止场景透出。离门面所在平面 1.15 米内会暂时隐藏底板，减少穿越时的遮挡。这时仍有可能看见背景。玩家重新进入可见范围时会重新下载门面的完整图案。
- 成本随附近玩家数增长。降低 PortalPattern.cs 里的 Width 和 Height 会减少客户端文字排版工作及进入范围时的下载量。加大 FrameSeconds 能降低持续同步频率。调整后请针对目标版本复测。不要把全服同步频率改低来处理一扇门。
- 查看源码中的 PortalPattern.Phase 和 Palette 修改纹路与配色。Gate.Show 设置摆放、灯光和门框。离线测试只需使用安装包的 DLL。源码复编在 Windows PowerShell 5.1 运行 `powershell.exe -NoProfile -File .\BuildAndCheck.ps1 -Managed '你的服务端目录\SCPSL_Data\Managed'`。构建检查覆盖图案格式、卡顿后的加载节奏和中途加入时的调色板顺序。

[LabAPI 文本接口](https://github.com/northwood-studios/LabAPI/blob/master/LabApi/Features/Wrappers/AdminToys/TextToy.cs) · [社区像素图示例](https://github.com/NanoBunTV/SCPSL-TextToyImages)
