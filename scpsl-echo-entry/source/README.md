# 回响 07 · 第一人称三维入场

使用 SCP:SL 14.2.9 和 LabAPI 1.1.7 的服务端插件。基于[视频的剪辑节奏](https://www.douyin.com/video/7619359772961279295)创作独立布景，参考 [SkyDuel 14.2.9](https://github.com/2763969685-glitch/motionlab-sl/tree/63e68c42ca228204706d84a0a37de678f53b8c2a/scpsl-skyduel/14.2.9) 的第一人称席位和父节点同步方式。无需 MotionLab、HintServiceMeow 或视频解码插件。

## 实现

- Set.cs 定义相机局部空间的模型。右手方向为 X 正向，上为 Y 正向，前方为 Z 正向。所有旋转用单位四元数。Sequence.cs 以秒为单位采样，把相同的刚体姿态送给游戏和预览。
- Handoff.cs 以卡面为基准放置手套、拇指、腕部和夹爪，先接触再释放。Hatch.cs 把卡片徽标的中心和尺寸按同一比例放大，以保持三个斜纹的十二个投影角相同。Express.cs 让列车与轨道反向运动，在经过高楼时旋转环境坐标系。
- Stage.cs 每批创建有限数量的 AdminToy。共 30 个隐藏根，538 个可见无碰撞几何件，15 个灯光。只更新根节点。出画组件停放在棚外。仅在地图原始坐标无法表示目标眼点时申请 WaypointToy。分批装配结束前不移动玩家。
- Seat.cs 保存每位玩家的状态，使用角色本人的第一人称视点。EntryPlugin.cs 处理增援、自动和手动放映、排队、个人跳过、控制权恢复与资源回收。音效由 EchoScore.cs 合成，EntrySound.cs 负责游戏内单声道回放。
- 此版本不含旧 HUD 动画。相同的插件名称便于停服后替换旧版。安装及权限见压缩包根目录说明。

| 时间（秒） | 三维运动 |
| --- | --- |
| 0–5.30 | 雨中纪念通道、夹爪伸出、手套接卡 |
| 5.30–7.40 | 卡片降出视野，视线抬向远景 |
| 7.40–10.83 | 再次举卡，扫描触点，徽标贴近视点 |
| 10.83–12.93 | 明暗切换和冰蓝舱锁对位，拉远看清舱室 |
| 12.93–17.35 | 锁环转动，闩锁上提，火星落下，双门滑开 |
| 17.35–20.13 | 侧看城市与交错列车 |
| 20.13–26.47 | 视线转向轨道，进站、收暗并回到当前对局 |

## 重建

安装 .NET 10 SDK。使用上传开发包中的 refs 和 offline 所在目录作为 DevKit。以下命令从 source 目录运行，产物为 bin/Release/net48/EchoEntry.dll。

    dotnet build -c Release -warnaserror -p:DevKit="/path/to/SL-LabAPI-14.2.9"
    dotnet run -c Release --project tests/EchoEntry.Tests.csproj
    dotnet run -c Release --project stage-tests/StageTests.csproj
    dotnet run -c Release --project seat-tests/SeatTests.csproj
    dotnet run -c Release --project audio-tests/AudioTests.csproj

测试覆盖 49 项联动、103 项舞台、53 项席位和 17 项音频检查。联动测试使用插件自身的控制器、席位、场景构建与采样代码，使用测试替身代替游戏、网络、Unity、时间及音频服务。这些检查不能验证真实的多人客户端显示。

## 生成三维演示

在支持 Metal 的 macOS 上使用 .NET 10、Xcode 命令行工具和带 libx264 的 FFmpeg。

    bash preview/render-film.sh

导出器直接调用游戏中的 Sequence 并生成临时 scene.json 和 echo.wav。预览器按 64 度垂直视场角投影。24 帧每秒的最后一帧覆盖到 26.50 秒，音轨时长 26.47 秒。软阴影、环境光遮蔽、泛光与材质高光是预览渲染器的效果。客户端使用原生材质与游戏内灯光。
