# UIU / MOOT 独立穿戴 1.0

[完整包](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-Full.zip) · [SL 14.2.9 插件](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-SL14.zip) · [SL 15.0 测试版插件](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-SL15.zip) · [全部下载及校验文件](https://github.com/2763969685-glitch/motionlab-sl/releases/tag/uiu-wear-v1.0.0)

![SL 14.2.9 离线实机，提亮版](Demo/four.png)

- 只需要角色时可下载 [四套穿戴模型与四名机舱演员](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-Models.zip) 或 [仅机舱演员与动作](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-1.0-Cabin.zip)。源码目录内的成品分别在 [models](models/) 和 [Cabin](Cabin/)。
- [离线模型查看器](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-MOOT.html) 下载后可在浏览器内打开。[实机提亮版](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-SL14.mp4) 和 [原始画面](https://github.com/2763969685-glitch/motionlab-sl/releases/download/uiu-wear-v1.0.0/UIU-Wear-SL14-Raw.mp4) 均为静音录像。
- [实测说明](Demo/实测说明.md) 记录了 SL 14.2.9 的离线实机验证。[接口及距离检查](checks/) 包含两版结果。SL 15.0 尚未完成实机验证，本版没有 40 人带宽实测数据。

UiuWear 是单独的 LabAPI 服务端插件。移植自本机 GOC 急袭 5.0 的穿戴、动作与可见性模块，使用 UIU 的四种林地迷彩外观。安装它不需要 GocSkills、GocWear、NtfDropIntro、第三方客户端或音频包。它不注册阵营、技能或增援事件，不播放入场动画，不授予武器。手持外观由玩家当前物品驱动。它不会替换原入场插件内的机舱演员。

## 安装与穿脱

从对应版本目录只取一份 UiuWear.dll，停服后放入 LabAPI/plugins/<端口>/，再启动测试服。14.2.9 对应 LabAPI 1.1.7，15.0 public-beta Build 27538155 对应 LabAPI 2。两个 DLL 同名，不能混装。仅 SL 14 安排原生客户端验收，15.0 仅完成离线编译和接口核对。

在 RA 控制台执行下列命令，需要 PlayersManagement 权限，目标应为本局存活的人类玩家。示例中 12 为玩家编号。

| 命令 | 功能 |
| --- | --- |
| `uiuwear on` | 自己穿 01 组长 |
| `uiuwear on 12 1` | 为 12 号玩家穿 01 组长，双筒夜视 |
| `uiuwear on 12 2` | 换成 02 资深探员，单筒夜视 |
| `uiuwear on 12 3` | 换成 03 奇术专员，交叉镜片 |
| `uiuwear on 12 4` | 换成 04 探员，琥珀护目镜 |
| `uiuwear status` | 查看当前穿戴列表、组装进度和可见度 |
| `uiulod inspect 12` | 查看发给 12 号观察者的各套物件数 |
| `uiuwear off 12` | 卸下 12 号玩家的外观 |
| `uiuwear off` | 卸下自己的外观 |

穿戴者第一人称隐藏自身模型，请从另一位玩家视角观察。角色切换、阵亡、离服和回合清场时会回收装扮。重复穿同一款会复用，换款会卸下旧款后分批组装。避免对同一名玩家同时开启多套常驻皮肤或其他控制 Fade 的插件。回滚时先卸下，停服并移走 UiuWear.dll。

## 其他插件调用

引用同一版本 UiuWear.dll，在服务器主线程、玩家角色就绪后调用全局类 `UiuWear`。穿戴请求按顺序分批执行。返回 true 表示已接收请求，实际组装状态另查。

```csharp
bool accepted = UiuWear.EquipKit(player, 1);
int number = UiuWear.GetKitNumber(player);
bool bound = UiuWear.IsBound(player);
// 需要卸下时
UiuWear.EquipKit(player, 0);
```

## 单独取模型

- Models 内每个 GLB 文件包含一人的全部 13 个刚性关节，可在支持 glTF 2.0 的软件中打开。离线查看器内嵌与插件同源的四套模型，支持拖动、视角和远近细节切换。查看器使用独立灯光和展示姿势。点击「原片动作」可以选取各角色原有的出镜动作，按播放或暂停，拖动进度条查看。查看器跟随人物，原 GLB 保留水平位移。
- 穿戴版只提供人体装备和关节，真实动作及手持物由游戏控制。JSON 是可编辑的部件表，坐标单位为毫米，前方 +Z，上方 +Y，旋转为 Unity Euler。不能直接把 GLB 或 JSON 放进 LabAPI 目录。
- 近景 233 件，包含 13 个关节和 220 个可见部件。首批为 32 件，远景为 85 件。按观察者控制显示，远近阈值分别为 22 和 18 米，另有房间和原生可见性过滤。手持物单列。件数属于结构数据，不代表网络实测。GOC 5.0 同口径为 407 和 112 件。

## 从入场片单独取出原演员

Cabin 目录提供原 4.6.0 的四名机舱演员，分别为独立的 GLB，包含原道具枪和本人出镜时的关键帧。已去掉运输机、灯光、音乐、界面和摄影机，并分别将每段动作首帧的水平位置居中。保留前进位移。选用 Ready、Advance、Signal、Formation 动作，03 另有 Ramp 舱门段。原片 02 为交叉面镜、03 为单筒。穿戴版重新分配了 02 和 03 的头盔，胸甲、四肢等也做了细化。GLB 使用刚性节点层级和原始配色，灯光、渲染和游戏内可能有差异。

重新拆片需要原工程 obj/long/NtfDrop.stage 及 NumPy、SciPy。在 standalone 下执行 `python -B tools/extract_actors.py ../obj/long/NtfDrop.stage bin/cabin`，或者直接使用包里的成品，不需要入场资源。

## 从源码构建

Windows PowerShell，.NET SDK 8，Python 3.10 以上，准备对应服务端 SCPSL_Data/Managed 引用。无需启动游戏即可编译。不要把 UiuFit.dll 安装到正式服。

```powershell
./build.ps1 -Managed 'D:/SL14/SCPSL_Data/Managed'
./build.ps1 -Managed 'D:/SL15/SCPSL_Data/Managed'
python -B tests/verify.py
python -B tools/build_viewer.py
```

构建读取 models/*.json，生成 bin/SL14 或 bin/SL15 下的 UiuWear.dll、GLB 和 Uniform.g.cs。只编译一版时以 `python -B tests/verify.py SL14` 或 `python -B tests/verify.py SL15` 检查。离线查看器从 bin/SL14 读取穿戴版 GLB。如需同时嵌入原演员，将 Cabin 下四个 GLB 放入 bin/cabin，再执行 tools/build_viewer.py。可通过 tests/Bindings.ps1 -Managed 指向对应版本的 Managed 检查接口和远近规则。单独导出一套用 `python -B tools/export_glb.py models/UIU-01-Lead.json Lead.glb`。如改动 tools/woodland.py 的设计后需要重置四份 JSON，执行 `python -B tools/woodland.py` 会覆盖已有模型配置。独立实机复测脚本 tests/Record.ps1 依赖本机离线实验室。
