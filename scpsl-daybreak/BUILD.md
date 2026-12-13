# 从源码构建与复测

## 编译

本目录是 [Daybreak.csproj](Daybreak.csproj) 所在目录。Windows 使用 .NET SDK 8.0.428、C# 12 和 net48 x64。项目可读取随 SL 14.2.9 开发包提供的 refs 与 offline 目录，也可直接读匹配的专服 Managed。编译器检查 LabApi.dll 的程序集版本 1.1.7.0，服主还须确认游戏为 14.2.9。引用文件、SDK 与微软参考包没有放入发行包。

在本目录中任选与本机路径匹配的一条编译命令。第一条假定开发包位于本目录旁边，第二条在没有开发包时需要本地 NuGet 缓存或可还原的 net48 参考包。

```powershell
dotnet build Daybreak.csproj -c Release "-p:DevKit=$((Resolve-Path '..\SL-LabAPI-14.2.9').Path)"
dotnet build Daybreak.csproj -c Release "-p:ManagedDir=D:\Servers\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed"
```

输出为 `bin/Release/net48/Daybreak.dll`。只改配置或 C# 时，不必重新生成几何与音频。两套编译引用在本机生成了 SHA-256 完全相同的 DLL。

## 本地验证

```powershell
dotnet run -c Release --project tests/events
dotnet run -c Release --project tests/full
python -B studio/check.py
```

- `tests/events` 将舞台与音轨替换为记录器。56 项席位、73 项事件与命令断言全部通过。涵盖写入前后回调退出、换角、断线、过期状态、重复启用、跳过、启动失败、碰撞恢复、限帧、静音及卸载。
- `tests/full` 编入全部 6 个产品源码和 2 个真实内嵌资源，以替身模拟 Unity、Mirror、MEC 和 LabAPI。101 项断言通过。覆盖 24 人共享场景、27 个不同装配失败位置与模式的组合、静默未入网、网络编号复用、坐标无法往返、静态子件丢失、其他音轨在用及音轨停止失败。日志中的注入警告为预期结果。
- `studio/check.py` 逐项复核几何、采样姿态、相机最小距离、母带和单声道下混。找到成片时还通过 ffprobe 解码计帧。需要 Python、NumPy、SciPy 和 FFmpeg。测试不使用专服或客户端。模拟中的分配量和消息数不能直接推导真实帧率与带宽。

## 改镜头和音乐

制作脚本在 Windows、Python 3.13、OpenGL 3.3 以上的显卡和 FFmpeg 7.1.1 上验证。FFmpeg 需含 libx264、libvpx-vp9、libopus。字体默认读取 Windows 的微软雅黑粗体和 Consolas 粗体，可用环境变量 DAYBREAK_CJK 和 DAYBREAK_LATIN 指定本机的字库路径。第三方 Python 包版本见 [requirements.txt](studio/requirements.txt)。在独立 Python 环境执行下列命令，脚本会覆盖对应的生成文件，建议先在工程副本中工作。

```powershell
python -m pip install -r studio/requirements.txt
python studio/flight.py
python studio/score.py
python studio/render.py stills 1.0 5.8 12.7 16.5
python studio/render.py film
python studio/viewer.py
python -B studio/check.py
```

成片和查看器会写到 studio 子目录。更改画面后需重新编译 DLL，发布时同时更新根目录的 MP4 和 HTML。用新输出代替旧成片前，查看轨道日出和着陆两处衔接。

| 复用目的 | 入口 | 重要约定 |
|---|---|---|
| 换场景或设计新镜头 | [flight.py](studio/flight.py) 的 Rig、join、at、bake | 单位米，+X 向右、+Y 向上、+Z 向前。根运动相对眼点，子件固定在根下。四元数顺序 xyzw。圆柱数据记全高，Unity 端局部 Y 乘 0.5 |
| 复用服务器布景 | [Stage.cs](src/Stage.cs) | 先登记、后生成，验证 Mirror 身份，子件只同步初始局部位姿。活跃时检查全部根并抽查 20 件，异常逆序回收。第 12 至 15 号组特指两组雨、暗幕与云幕，取消平滑，改组顺序要同步修改 |
| 复用个人退出和多人调度 | [Seat.cs](src/Seat.cs)、[EntryPlugin.cs](src/EntryPlugin.cs) | 一名玩家一个生命快照。装配完成才更改状态。停止前先注销观众，同步回调期间延迟恢复。相同状态标志没有外部所有权标记 |
| 复用程序配乐 | [score.py](studio/score.py)、[EntrySound.cs](src/EntrySound.cs) | 同一个 48 kHz 时钟输出双声道 WAV 与单声道小端 PCM16。入场同步音轨按约定起点对齐 480 样本边界，离场移除该听众 |
| 离线影片 | [render.py](studio/render.py)、[scene.frag](studio/scene.frag)、[finish.frag](studio/finish.frag) | GPU 绘制三维形体，执行两次子帧采样、深度遮蔽、材质与辉光。局部点光作为游戏灯光参数保存，离线光照单独计算 |
| 交互查看器 | [viewer.js](studio/viewer.js)、[viewer.py](studio/viewer.py) | 读取同一个二进制，按组和几何类型合并实例，镜头时间取视频播放头。暂停时只在视角或尺寸变化时重画 |

**格式约定**　当前 DB07 小端文件头用 4 字节标识、组数、帧数和帧率，随后每组写入部件数、45 字节部件记录、540 条 29 字节的显隐与位姿记录。读写器、着色器和测试按 16 组、30 fps、18 秒交付。改变组数或片长时，同步调整 Stage、flight、score、render、viewer 和测试中的对应约束。

**素材与授权范围**　本工程采用用户提供的《轮回》简模清单和查看器引擎，席位、事件与测试基于给定《回响》《雾港》源码改写。雨线分组参考《迟雨》，镜头时间和层次设计参考《断讯》。新镜头、座舱、机库、光照程序、配乐与拟音随工程交付。Three.js 沿用随包 [MIT 许可](studio/THREE-LICENSE.txt)。未另行授予原项目或第三方素材的再分发权。