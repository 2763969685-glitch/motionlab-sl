# 绝对保密 / SITE-02 CLASSIFIED (v1.0.0 · 低带宽分段同步版)

**9 秒四拍第一人称三维收容室入场插件，面向 SCP:SL 14.2.9 与 LabAPI 1.1.7。** 灵感源自科幻概念《绝对保密》：气密闸门泄压对开，镜头贴地穿行无菌收容区，在双声收容警报中加速推镜至猩红玻璃收容舱前，锁定悬浮暗黑异常体与重低音心跳定格。

针对 SCP:SL 多人专服中**实时网格/AdminToy 网络同步带宽压力大**的核心痛点，本工程从**网格优化、三段流式分段同步、发包整形与降频调度**三层进行了端到端重构，所有指标均通过真实 C# 舞台源码与内嵌二进制资产的自动化基准测试（485 项断言全通过）实测验证。

## 交付成品

- **服务端插件（单文件免依赖）**：[`release/ClassifiedEntry.dll`](release/ClassifiedEntry.dll)（`956 KB`，已内嵌 57.3 KB 三档 LOD 场景资产 `classified.bin` 与 843.8 KB 48 kHz 单声道配乐 `score.pcm`）
- **交互式离线 3D 入场与带宽查看器**：[`release/ClassifiedEntry.html`](release/ClassifiedEntry.html)（`639 KB`，双击离线打开；支持切换 `SL Lite / Standard / UltraLite / 高模合并版`、自由巡检透视门后流式加载、分段着色、实时 Mirror 带宽曲线对照与一键录制 9 秒 `.WebM` 视频）
- **合并优化版 3D 资产（glTF 2.0）**：[`release/scp_sl_containment_room_opt.glb`](release/scp_sl_containment_room_opt.glb)（`849 KB`，Draw Calls 由 `426` 压至 `35`，完整保留气密门与异常体动画节点）
- **默认配置文件与校验清单**：[`config.yml`](config.yml) · [`release/SHA256SUMS`](release/SHA256SUMS)

---

## 三大核心带宽与网格优化机制

### 1. 网格优化（SCP:SL 原生几何压缩 + Web/GLB 材质合批）

- **SCP:SL 三档 LOD 编排（零碰撞静态子件）**：将原始 `426` 网格 / `67,140` 三角面高模按视觉轮廓重编为 SCP:SL 原生 `PrimitiveObjectToy` + `LightSourceToy`，全部可见几何设置 `PrimitiveFlags.Visible`（无物理碰撞体）、`IsStatic = true`（零逐帧 Transform 发包），挂接在极少数动态根节点下随父节点刚体运动。
  - `Standard`：`233` 件（含 5 根 / 6 灯，完整波纹管网与悬浮余烬）
  - `Lite`（**默认推荐**）：`186` 件（含 4 根 / 6 灯，较原始 426 网格 **-56.3%**，较传统 527 件入场舞台 **-64.7%**）
  - `UltraLite`（40 人+ 高负载服）：`120` 件（含 4 根 / 4 灯，**-71.8%**）
- **GLB 高模网格优化（[`studio/optimize_glb.mjs`](studio/optimize_glb.mjs)）**：按材质静态合批（`mergeGeometries`）、共享顶点重索引（`mergeVertices`）、无贴图 PBR 材质剥离冗余 UV、波纹管与异常体触须细分平衡，同时保持 `Airlock_Door_Left` / `Airlock_Door_Right` / `Anomaly_Core` 独立可动：

| GLB 指标 | 优化前（原始高模） | 优化后（`scp_sl_containment_room_opt.glb`） | 降幅 |
| --- | ---: | ---: | ---: |
| 网格 / Draw Calls | `426` | **`35`** | **`-91.8%`** |
| 三角面数（Tris） | `67,140` | **`35,444`** | **`-47.2%`** |
| `.glb` 文件体积 | `2,330.8 KB` | **`849.3 KB`** | **`-63.6%`** |

### 2. 分段同步（三段空间-时间渐进流式加载 + 门后提前回收）

传统入场插件在开场前一次性生成全套 400–550 件物件，造成剧烈的开场 `ObjectSpawnMessage` 发包尖峰；`ClassifiedEntry` 采用**零穿帮三段流式调度**：

| 阶段 | 时间窗 | 同步内容 | 工程收益 |
| --- | --- | --- | --- |
| **Seg 0（开场预热）** | `t < 0.0s` | 仅门外前厅、双开重型气密门、主室大轮廓与门外灯（Lite 仅 `43` 件） | 预热件数 **-81.6%**，`< 0.25s` 极速开播 |
| **Seg 1（门后流式）** | `0.0s – 1.85s` | 气密门紧闭/初开遮挡视线期间，在后台按令牌桶流式生成实验室管网、设备台与 7 名防化员 | **零视觉穿帮**，开场峰值带宽压平至 `≤ 8.2 KB/s` |
| **Seg 2（近景预热）** | `1.75s – 4.10s` | 与 Seg 1 错峰非重叠流式加载玻璃收容舱细节、壁挂监测舱、猩红灯组与悬浮异常体 | 第三拍加速推镜前 100% 就绪 |
| **Seg 0 提前回收** | `t ≥ 3.30s` | 镜头越过气密门后，立即停更门扇根节点并分帧销毁镜头背后的门外走廊与气密门（`24–32` 件） | 放映中段即释放实体槽位与内存，退场零尖峰 |

### 3. 发包优化（双令牌桶 MTU 整形 + 自适应降频 + 错峰 + 死区/量化过滤）

- **双令牌桶带宽整形（[`src/PacketBudget.cs`](src/PacketBudget.cs)）**：同时约束持续速率（`MaxKBpsPerClient`）与单帧突发上限（`480–780 B/tick`），确保**每个服务器帧的出站同步包均小于单 Ethernet/UDP MTU（1,200 B）**，从根源消除 LiteNetLib 分片与客户端卡顿。动画根节点始终优先消耗令牌，后台流式生成与回收仅使用剩余余量。
- **自适应发包频率 + 客户端平滑插值**：平稳推镜阶段（第 1/2/4 拍）主场景根降至 `15 Hz`、异常体 `12 Hz`，配合匹配的 `MovementSmoothing` 由 Unity 客户端丝滑插值；仅在第 3 拍加速冲刺（`4.45–7.25s`）自动提频至 `24 Hz`。
- **错峰调度与死区过滤**：次级根节点按 `StaggerSlot` 错开在不同服务器帧发包；位移 `< 1.5 mm` 或旋转 `< 0.16°` 跳过 SyncVar 写入；动态灯光采用 `6%` 亮度量化滞回死区，平稳段灯光发包为 **`0`**；同波 24+ 观众共享单套 `O(1)` 舞台，音频通过 `AudioTransmitter.ValidPlayers` 严格仅向观演玩家发送。

---

## C# 真实引擎实测带宽对比（`tests/Full.csproj`，485 项断言全通过）

> 以下数据由 [`tests/Program.cs`](tests/Program.cs) 直接驱动真实产品源码 [`Stage.cs`](src/Stage.cs) + [`PacketBudget.cs`](src/PacketBudget.cs) 与内嵌 `classified.bin` 运行完整 9.0 秒入场（含预热与分帧退场）实测生成，完整 JSON 见 [`studio/bandwidth_benchmark.json`](studio/bandwidth_benchmark.json)。

| 配置方案 | 在网物件 | 预热件数 | 根节点发包 | 灯光发包 | 单人总流量 | 平均速率 | 1s 峰值带宽 | 单帧峰值 | 24 人服峰值出站 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| **原始 426 网格逐件 30Hz**（未优化基线） | 437 | 437 | 115,020 | 2,700 | 5,053.29 KB | 561.48 KB/s | 555.00 KB/s | 52,696 B | **104.06 Mbps** |
| **Monolithic Standard 30Hz**（未分段/未降频） | 234 | 234 | 986 | 312 | 71.01 KB | 7.89 KB/s | 27.69 KB/s | 3,896 B | **5.19 Mbps** |
| **Optimized Standard**（三段+整形+降频） | 234 | **49** | **333** | **101** | **44.71 KB** | **4.97 KB/s** | **10.05 KB/s** | **748 B** | **1.88 Mbps** |
| **Optimized Lite（默认推荐）** | **187** | **43** | **278** | **101** | **36.10 KB** | **4.01 KB/s** | **8.21 KB/s** | **600 B** | **1.54 Mbps** |
| **Optimized UltraLite（40人+服）** | **121** | **36** | **279** | **62** | **26.56 KB** | **2.95 KB/s** | **5.43 KB/s** | **480 B** | **1.02 Mbps** |

**核心优化成果（默认 `Lite` 档）**：
- 对比未优化原始 426 网格：单人总流量 **`-99.3%`**，1s 峰值带宽 **`-98.5%`**。
- 对比已有父子层级但未分段/未降频的 `Monolithic 30Hz`：1s 峰值带宽 **`-70.4%`**（`27.69 → 8.21 KB/s`），单帧峰值 **`-84.6%`**（`3,896 → 600 B`，严格低于单 UDP MTU），根节点变换发包 **`-71.8%`**，灯光发包 **`-67.6%`**。

---

## 四拍镜头时间轴（9.0 秒）

| 拍次 | 时间 | 画面与灯光动作 | 音频与同步事件 |
| --- | --- | --- | --- |
| **01** | `0.0–2.0s` | 门外走廊起步，重型双开气密门滑开，冷白硬光透入门缝 | 泄压嘶声 + 液压门轰鸣；**Seg 1 在门后完成流式加载** |
| **02** | `2.0–4.5s` | 低机位沿中央金属通道穿行，掠过顶部放射波纹管与 7 名白防化员 | 无菌室通风低鸣 + 遥测提示音；**Seg 2 流式预热，3.3s 起提前回收 Seg 0** |
| **03** | `4.5–7.5s` | 唯一一次加速推镜至玻璃舱前停稳；顶灯压暗，猩红核心与侧舱亮灯 | 两声收容警报（`4.95s` / `5.85s`）；主场景根自动升频至 `24 Hz` |
| **04** | `7.5–9.0s` | 异常体在猩红逆光中缓慢旋转微搏，机位极慢前倾定格收尾 | 重低音双心跳冲击（`7.80s` / `7.98s`）；退场瞬时隐身并分帧销毁 |

---

## 安装与命令（SCP:SL 14.2.9 + LabAPI 1.1.7）

1. 停服，将 [`release/ClassifiedEntry.dll`](release/ClassifiedEntry.dll) 放入对应端口的 LabAPI 插件目录（例如 `%APPDATA%\SCP Secret Laboratory\LabAPI\plugins\7777\`），避免与 `global` 重复安装。
2. 开服后会在配置目录生成配置，可参考 [`config.yml`](config.yml) 调整 `lod_preset`（`Lite` / `Standard` / `UltraLite`）与 `auto_play`。
3. **共存说明**：与 `Daybreak`、`EchoEntry`、`FogHarbor` 同服部署时，默认 `auto_play: false` 不会冲突；如需自动触发九尾狐增援入场，请仅保留其中一个插件的 `auto_play: true`。

### 游戏内与控制台命令

- **客户端控制台**：
  - `.classified`（需 `PlayersManagement` 权限）：立即试映 9 秒三维入场
  - `.classified stop`：个人随时跳过并无损恢复原位/装备/视角
  - `.classified on` / `.classified off`：个人开启或关闭自动入场放映
- **Remote Admin / 服务端控制台**：
  - `classified status`：查看当前放映状态、在网物件数与实时带宽
  - `classified stats`：打印最近一次放映的完整 Mirror 发包与带宽实测汇总
  - `classified lod <standard|lite|ultralite>`：热切换下次放映的 LOD 网格档位
  - `classified play <玩家ID>` / `classified stop <玩家ID|all>`：指定玩家试映或中止放映

---

## 从源码重建与本地复测

需要 `.NET 8+ SDK`、SCP:SL 14.2.9 专服 `Managed` 引用（`LabApi.dll 1.1.7.0`）、Python 3.10+（带 NumPy）与 Node.js 20+：

```powershell
# 1. 重新编译 CL02 三段多档场景与 48 kHz 音轨
python studio/compile_scene.py
python studio/score.py

# 2. 编译服务端插件 DLL（严格 -warnaserror）
dotnet build ClassifiedEntry.csproj -c Release -warnaserror "-p:ManagedDir=D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed"

# 3. 运行 485 项自动化集成测试与真实 Mirror 带宽基准测试
dotnet run -c Release --project tests/Full.csproj -- studio/bandwidth_benchmark.json

# 4. 重新生成合并优化版 GLB 与离线 HTML 3D 查看器
node studio/optimize_glb.mjs
node studio/build_viewer.mjs
```
