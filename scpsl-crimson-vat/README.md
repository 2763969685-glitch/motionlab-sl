# CrimsonVat — BIO-VAT SECTOR 09（猩红培养舱）

基于 `Dongjun_art` 概念原画与 Blender 渲染/线框结构重制打造的 **SCP: Secret Laboratory 14.2.9 + LabAPI 1.1.7** 低带宽分段同步 9 秒三维入场插件与离线 3D 资产包。

- 与 `ClassifiedEntry`、`Daybreak`、`EchoEntry`、`FogHarbor` 保持独立空间坐标（`Stage.Eye = (236, 384, -174)`）、独立命令（`.crimsonvat` / `.vat` / `.biovat`）与默认 `auto_play: false`，可同服无冲突共存。

## 发布产物（`release/`）

| 文件 | 大小 | 说明 |
| --- | ---: | --- |
| `CrimsonVat.dll` | 958.5 KB | 单文件 SCP:SL 14.2.9 / LabAPI 1.1.7 插件，内嵌三档 `CV02` 场景二进制（59.8 KB）与 48 kHz 9s 定制音轨（843.8 KB） |
| `crimson_vat_opt.glb` | 627.8 KB | 静态按材质合批优化版 glTF 2.0 模型（547 → 25 Draw Calls，-95.4%），完整保留防爆闸门、悬浮人形与左右蜘蛛无人机独立动画节点 |
| `CrimsonVat.html` | 636.7 KB | 零外网依赖离线 3D 查看器（支持高模/三档 SL AdminToy 实时切换、四拍跳转、分段流式着色、WebAudio 同步音效、9s WebM 录制与 C# 实测带宽曲线） |
| `SHA256SUMS` | — | 发布文件 SHA-256 校验清单 |

## 9 秒四拍入场演出与三段流式同步

1. **0.0–2.0s｜防爆闸门泄压升起（Seg 0 预热 + Seg 1 门后流式加载）**
   - 预热仅生成封闭通道、垂直防爆闸门（`Root 4`）与圆柱深井核心外壳（Lite 仅 38 件）。
   - 闸门借泄压嘶声与液压轰鸣升起，同时后台流式装配 12 柱交叉桁架、高空钢构天桥、披风持红刃观察者与 4 根缠绕血红脉管的重型液压泵。
2. **2.0–4.6s｜天桥纵深 · 机械蜂群警戒（Seg 2 错峰预热 + Seg 0 提前回收）**
   - 镜头滑上钢构天桥，左右两台多眼机械蜘蛛无人机（`Root 1 / Root 2`）掠过深井两侧；`t ≥ 3.35s` 过门后立即停更并分帧回收镜头背后的通道与闸门（提前释放 15–16 件）。
3. **4.6–7.4s｜猩红培养舱过载亮灯 · 仰拍推进（24 Hz 加速推镜）**
   - 镜头切入原画标志性低机位仰拍构图：左侧天桥与披风持刃者、上方 6 个悬吊红液储罐、中央六棱透明猩红培养舱与左右红眼无人机同框，冷白环境压暗，猩红灯组伴随双声深井警报过载亮起。
4. **7.4–9.0s｜SECTOR 09 · 舱内人形受试体苏醒**
   - 镜头缓推贴近猩红玻璃，舱内悬浮人形（`Root 3`）微幅苏醒转体，重低音双连心跳落地定格，退场时先瞬间隐身再分帧回收，零卡顿与零残留。

## 实测 Mirror 带宽对比（`tests/Full.csproj` · 476 项断言全通过）

| 方案（`studio/bandwidth_benchmark.json`） | 在网物件 | 预热件数 | 根同步包 | 灯光包 | 单人总流量 | 1s 峰值带宽 | 单帧峰值 | 24 人服峰值出站 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 原始 547 网格逐件 30Hz（未优化基线） | 555 | 555 | 147,690 | 1,890 | 6,456.85 KB | 709.22 KB/s | 66,772 B | 132.98 Mbps |
| Monolithic Standard 30Hz（未分段/未降频） | 283 | 283 | 1,139 | 261 | 80.66 KB | 33.40 KB/s | 3,896 B | 6.26 Mbps |
| **Optimized Standard** | 283 | 38 | 366 | 71 | 52.80 KB | 12.52 KB/s | 840 B | 2.35 Mbps |
| **Optimized Lite（默认推荐）** | **233** | **38** | **363** | **71** | **46.07 KB** | **9.99 KB/s** | **628 B** | **1.87 Mbps** |
| **Optimized UltraLite（40人+服）** | **138** | **34** | **360** | **51** | **32.90 KB** | **6.35 KB/s** | **508 B** | **1.19 Mbps** |

## 安装与命令

- 将 `release/CrimsonVat.dll` 复制至 `LabAPI\plugins\<端口>\`，启动后自动生成配置（默认 `auto_play: false`、`lod_preset: Lite`）。
- 玩家命令：`.crimsonvat`（管理员试映）、`.crimsonvat stop`（跳过）、`.crimsonvat on|off`（个人开关），别名 `.vat` / `.biovat`。
- 控制台/RA 命令：`crimsonvat status`、`crimsonvat stats`、`crimsonvat lod <standard|lite|ultralite>`、`crimsonvat play <ID>`、`crimsonvat stop <ID|all>`。
