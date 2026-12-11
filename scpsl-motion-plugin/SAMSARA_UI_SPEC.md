# MTF Tau-5「轮回 / SAMSARA」全流程高科技 UI 与视效规范

> 统筹衔接三大线程的全部步骤：
> - **开篇剪辑**：`SCP秘密实验室入场动画构思`（1~9 刀无敌少侠风剪辑 → 激活指令）
> - **第一人称穿甲 & 10 秒平视坠落**：`SCP 特殊角色第一人称入场动画`（`ArmorEntranceRig`，28s 着装 + 2.65s 转运 + 10s 坠落 + 0.86s 白光）
> - **ORBITAL-07 巨型地球空间站投放**：`SCPSL Asset and Path Report`（`LEAK-02 v2.2`，560m 地球 + 格陵兰岛 + 模块化以太基座）

---

## 一、高科技科幻 HUD 词库（航天再入 × 机甲神经同步 × SCP 轮回设定）

### 1. 神经唤醒与克隆体自检（Neural Boot & Iteration）
| 中文表达 | 硬核英文术语 | 使用阶段 |
| :--- | :--- | :--- |
| 突触链路接通 | `DNL // DIRECT NEURAL LINK` | 0.0–0.65s 睁眼 |
| 迭代体编号 | `HOST: IRANTU // ITERATION #43` | 睁眼 & 面罩 |
| 皮层神经同步率 | `CORTEX SYNC 99.4%` | 睁眼 & 目镜 |
| 应急预案评级 | `CONTINGENCY: HIGHLY EXPENDABLE` | 转运进舱 |

### 2. 机甲装配与气密自检（Armor Assembly & Hermeticity）
| 中文表达 | 硬核英文术语 | 使用阶段 |
| :--- | :--- | :--- |
| 光学空间标定 | `OPTICAL FIT // BIT` | 0.65–3.75s |
| 液压夹持峰值 | `HYDRAULIC TORQUE 24.0 MPa` | 3.75–14.55s |
| 高压电弧焊缝锁死 | `ARC SEAM WELD // LOCKED` | 12.85–14.55s |
| 以太动力炉点火 | `AETHER REACTOR IGNITION` | 15.18–17.2s |
| 伺服腕部扭矩自检 | `SERVO WRIST DIAGNOSTIC` | 15.9–17.5s |
| **气密完整性** | **`HERMETIC SEAL 0% -> 100%`** | **22.65–24.50s** |
| **舱内正压 / 供氧** | **`CABIN 101.3 kPa · O2 99.8%`** | **22.65–24.50s** |
| **眼部认知滤镜** | **`OCULAR SCRAMBLE: ACTIVE`** | **22.0–28.0s** |
| **皮下奇术铭文** | **`SUBDERMAL WARDING: ONLINE`** | **22.0–28.0s** |
| **休谟现实稳定指数** | **`HUME INDEX 1.00 Hm [NOMINAL]`** | **22.0–28.0s** |
| 装配舱均压泄压 | `BAY DEPRESSURIZATION // VENTING` | 25.0–27.1s |

### 3. 轨道空间站与大气再入（Orbital Drop & Atmospheric Re-entry）
| 中文表达 | 硬核英文术语 | 使用阶段 |
| :--- | :--- | :--- |
| 轨道投放站识别 | `ORBITAL-07 // PROJECT SAMSARA` | 轨道全景 |
| 投放目标坐标 | `TARGET: GREENLAND // SITE-02` | 轨道全景 |
| 模块化以太基座 | `MODULAR AETHER BASE · CHARGING` | 发射井充能 |
| 离轨弹道分离 | `DE-ORBIT SEPARATION // POD-01` | 弹射瞬间 |
| 大气再入界面 | `ENTRY INTERFACE // ALTITUDE` | 10s 坠落前期 |
| 终端马赫数 | `VELOCITY: MACH 14.2` | 10s 坠落中段 |
| 惯性阻尼过载 | `INERTIAL LOAD: 11.8 G` | 10s 坠落高潮 |
| 气动热障烧蚀 | `ABLATIVE TPS: 2,480 K` | 10s 坠落高潮 |
| 等离子体黑障通讯中断 | `[!] PLASMA SHEATH BLACKOUT` | 坠落 4s–7.5s（乱码抖动） |
| 动能势能转换器过载 | `P.E.C. CONVERTER: 100% OVERLOAD` | 坠落 0–10s |
| 触地势能脉冲释放 | `P.E.C. DISCHARGE // IMPACT` | 触地白光 0.86s |

---

## 二、全流程 8 阶段 UI 布局原则（100% 适配 SCP:SL TMP + HSM）

1. **中心视野零遮挡**：所有信息集中在 **顶部单行状态条 (`Y=52`)**、**左侧窄列 (`Y=210`)**、**右侧窄列 (`Y=210`)** 和 **底部极简阶段字幕 (`Y=835`)**，把屏幕中心 100% 留给 3D 机械臂、电焊火花、560m 巨型地球、空间站和降落舱窗外气流。
2. **统一 5 色视觉体系**：沿用 `SuitPalette`（青发光 `#22E8FF`、战甲蓝 `#3B82D6`、陶瓷白 `#D8E4F0`、钛灰 `#8A99AD`），高危/黑障切猩红 `#FB7185` / 琥珀 `#F59E0B`，验收通过切翡翠绿 `#34D399`。
3. **无深色 `<mark>`、无缺字方块、100Hz 子步进弹簧防 NaN**：所有字体严格锁定 `[14, 30]`，所有透明度均使用 8 位 RGBA `<color=#RRGGBBAA>`。

---

## 三、给 `ArmorEntranceRig` 与 `LEAK-02` 的一行代码联动接口

两边的插件只需引用 `MotionLabSL.dll`（`Private=false`），即可实时同步驱动整套 UI：

```csharp
using MotionLabSL.Api;
using MotionLabSL.Modules;

// 方式 A：由外部时间轴逐帧精准同步（零时间漂移，推荐！）
// 在 ArmorEntranceRig 的 Evaluate(t) 里每帧调用：
MotionLabApi.SyncSamsaraFrame(player, SamsaraStage.Assembly, t);

// 在进入转运 / ORBITAL-07 全景 / 10 秒坠落 / 触地白光时分别传对应 Stage：
MotionLabApi.SyncSamsaraFrame(player, SamsaraStage.PodTransfer, transferSeconds);
MotionLabApi.SyncSamsaraFrame(player, SamsaraStage.OrbitalStation, panoramaSeconds);
MotionLabApi.SyncSamsaraFrame(player, SamsaraStage.OrbitalDrop, fallSeconds);
MotionLabApi.SyncSamsaraFrame(player, SamsaraStage.ImpactWhiteout, whiteSeconds);

// 结束落地交回战斗时关闭剧场 UI（自动恢复日常灵动岛与血条）：
MotionLabApi.StopSamsaraCinematic(player);

// 方式 B：独立自动播放完整 49.3 秒全流程（也可游戏内按 ~ 输入 .motion samsara 实测）
MotionLabApi.StartSamsaraCinematic(player, SamsaraStage.Assembly, codename: "IRANTU", iteration: 43);
```
