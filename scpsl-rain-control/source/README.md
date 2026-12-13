# 迟雨 · RainControl 1.0.0

适配 SCP: Secret Laboratory Dedicated Server 14.2.9、LabAPI 1.1.7 和 .NET Framework 4.8 x64。安装与控制见压缩包根目录的「先读我.txt」。

## 从源码构建

使用 .NET 10 SDK。将 SCP-SL-14.2.9-LabAPI-1.1.7-DevKit.zip 解压得到的 SL-LabAPI-14.2.9 目录放到 source 的同级目录，或把开发包的 refs、offline 两个文件夹复制到项目文件旁。在包含 RainControl.csproj 的目录中运行以下命令。

    dotnet build -c Release

也可以直接指定含 refs 和 offline 的目录。

    dotnet build -c Release -p:DevKit="/path/to/SL-LabAPI-14.2.9"

成品是 bin/Release/net48/RainControl.dll。请勿部署编译引用或把开发包复制进插件目录。开发包及第三方插件均未随成品分发。

## 模拟测试

    dotnet run -c Release --project tests/RainControl.Tests.csproj

测试工程直接编译 src 中的源文件，使用 LabAPI、Unity、MEC 的测试替身。测试会执行真实的音频合成函数，验证物件生命周期、权限、命令解析、时长、遮挡条件、雨区分配、几何物件预算、字幕和音频路由等。覆盖范围不包括专服实际坐标与物理、图形材质、Mirror 同步、Opus 播放或第三方 HUD 的实机表现。

## 实现说明

- RainPlugin 用同一个截止时间控制定时停雨，换挡不留旧计时器。回合结束、重启、服务器关闭和插件卸载时统一清理。
- RainField 每 0.25 秒重新采集地表玩家，6 米内合并雨区。每组的 12 条静态雨丝由一个动态父物件带动，主循环目标上限为每秒 30 次。优先复用已生成的组。
- RainGroup 使用灰蓝与银色的半透明细线，局部穿插暖色。两种慢速风力变化共同控制倾斜和下落节奏。雨丝在下一次下落前才改变轨迹。
- RainSound 在后台生成 17 秒的单声道循环。RainAmbience 复用原生音频发送器并筛选收听者。音量设为 0 即不创建播放器。
- RainCaption 可选调用 MotionLabSL 的 ShowToast 接口。关闭时不会向玩家发送提示。

代码结构和父子物件同步方案参考 [MotionLab SL](https://github.com/2763969685-glitch/motionlab-sl/tree/63e68c42ca228204706d84a0a37de678f53b8c2a) 的 SkyDuel 14.2.9 与 HUD 接口。使用 [Northwood LabAPI 1.1.7](https://github.com/northwood-studios/LabAPI/tree/84b0da472e3ce42bf86cb49bde8379d00605a8f6) 的公开接口。
