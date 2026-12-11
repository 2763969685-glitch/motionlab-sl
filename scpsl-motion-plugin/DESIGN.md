# MotionLabSL — SCP: Secret Laboratory 物理微动效插件设计文档

## 1. 设计背景与 SCP:SL 技术边界

在网页中可以用 CSS/JS 实现 60fps 的 36 种微动效，但 **SCP: Secret Laboratory（SCP:SL）原版客户端不允许加载自定义前端网页或客户端 Mod**。要让所有原版玩家进服即享丝滑、有生命力的 UI 动效，必须基于 SCP:SL 服务端原生的三大渲染与交互通道进行重构：

| 通道 | 底层技术 | 能实现的动效类型 | 帧率 / 限制 |
| :--- | :--- | :--- | :--- |
| **2D 屏幕 HUD** | **HintServiceMeow (HSM)** + Unity **TextMeshPro (TMP)** 富文本 | 灵动岛展开/收缩、亚像素进度条、伤害抖动、乱码解码、打字机简报、堆叠通知、弹性滑块 Tab | 推荐 **10–12 Hz**（单帧 `< 1.2KB`，静止 0 发包） |
| **玩家交互输入** | **SCP:SL 14+ 原生 Server-Specific Settings (SSS)** | 快捷键唤起战术菜单（如 `F4`）、玩家自定义「动效完整/精简/关闭」、快捷开关 | 原生免指令，无需控制台 |
| **3D 场景全息 UI** | **AdminToys (`TextToy` + `PrimitiveObjectToy`)** | 914 状态全息板、毒气/核弹 3D 倒计时、门禁扫描悬浮提示、撤离点呼吸光柱 | 服务器 `15–20 Hz` 插值，仅对视野内玩家高价值区域部署 |

### 推荐技术栈
- **服务端框架**：**EXILED 9.x**（或直接基于官方 **LabAPI 1.x**，本设计核心引擎与框架解耦，仅事件桥接层不同）
- **HUD 调度层**：**HintServiceMeow (HSM)**（解决多插件 Hint 互相覆盖/闪烁问题，独立坐标图层管理）
- **协程调度**：**MEC (`Timing.RunCoroutine`)** + 脏标记（Dirty-Check）局部刷新

---

## 2. 将「36 个 UI 微动效」转化为 SCP:SL 对局体验

并不是把网页按钮硬搬进射击游戏，而是**按对局场景精挑细选、克制落地**，让每一个动效都承载真实的战术信息与沉浸感：

### 模块 A：顶部灵动岛战术栏（Dynamic Island HUD）
> 融合原型：`#07 Dynamic Island` + `#13 AI Thought Pill` + `#34 Stacking Toast` + `#36 Badge Pulse`
- **待机态（Compact）**：顶部居中极简胶囊 `● 08:42 │ 存活 14`（半透明 `<mark>` 背景，几乎不遮挡视野）。
- **事件展开态（Spring Morph）**：胶囊宽度、色带、内文字号在 350ms 内按弹簧过冲曲线（`SpringOvershoot`）展开：
  - **MTF / CI 增援**：蓝色/绿色呼吸点 + 增援倒计时胶囊。
  - **SCP-079 入侵 / 断电**：青色文字解码（`Text Scramble`）切换为 `⚠ 079 ACCESS OVERRIDE`。
  - **核弹警报（Alpha Warhead）**：猩红脉冲闪烁 + 实时倒计时滚动数字。
  - **击杀 / 救援反馈**：短暂弹出 `+1 击杀 · 确认 ✓`，1.8 秒后平滑收回待机态。

### 模块 B：阵营开局解码入场（Role Reveal & Briefing）
> 融合原型：`#15 Matrix Text Scramble` + `#14 Streaming Typewriter` + `#24 Staggered List Cascade`
- 每次刷新身份（或重生为九尾狐/混沌/SCP）时触发 3.5 秒电影感入场：
  1. **0.0s–0.7s**：阵营主标题通过随机机密符号解码锁定（例如 `N#F-E11 ████` → `九尾狐 · 指挥官`）。
  2. **0.7s–1.8s**：下方 3 条本角色战术目标以 `120ms` 错峰自下而上（`<voffset>` + `<alpha>`）依次滑入。
  3. **1.8s–3.2s**：底部基金会机密提示以打字机节奏逐字输出，随后柔和淡出归位，不干扰战斗。

### 模块 C：门禁卡与读条交互反馈（Keycard Scan & Action Ring）
> 融合原型：`#17 Biometric Face Scan` + `#04 Submit→Check Morph` + `#26 Invalid Shake` + `#20 Liquid Progress`
- **刷门禁卡（`InteractingDoor`）**：
  - 权限通过：准星下方短促展开扫描框 `[ ▓▓▓ 权限核验通过 · O5 ✓ ]` 并弹性缩放收尾。
  - 权限不足：红框 + **阻尼水平抖动**（利用 TMP `<pos>` 在 360ms 内产生 `-18 → +16 → -11 → +7 → 0` 衰减位移），直观提示「需要更高权限」。
- **物品读条 / 自定义技能**：
  - 采用 Unicode 8 阶亚像素方块字符（`▏▎▍▌▋▊▉█`），即使在仅 12 字符宽的进度条上也能呈现 **96 级丝滑分辨率**，告别一格一跳的锯齿感。

### 模块 D：战术状态与弹性数值（Tactical Vitals & Hit Feedback）
> 融合原型：`#19 Staggered Odometer` + `#20 Elastic Progress` + `#26 Damage Shake`
- **延迟残影血条（Delayed Damage Trail）**：扣血瞬间主血条立刻缩短，白色/橙色残影条延迟 180ms 后以 `EaseOutExpo` 滑向目标值，打击感极强。
- **数字平滑滚动**：AHP 护盾、插件积分、SCP-079 电力值变化时采用插值滚数而非生硬跳变。
- **受击微抖**：血量骤降时状态条轻微横向阻尼抖动 + 短暂猩红高亮。

### 模块 E：SSS 快捷键战术菜单（Command Palette & Elastic Tabs）
> 融合原型：`#18 ⌘K Command Palette` + `#31 Elastic Tab Indicator` + `#11 Smooth Accordion`
- 绑定 SCP:SL 14+ **SSS 按键**（默认 `F4` 打开/关闭，`Q/E` 或数字键切页）：
  - 居中弹出半透明战术面板，顶部标签栏（`战绩 / 技能 / 商店 / 动效设置`）通过 `<pos>` 滑块指示器平滑移动切换。
  - 内置玩家个人动效开关（`完整 12Hz / 精简 6Hz / 关闭`），立即生效并持久化。

### 模块 F：设施内 3D 全息交互牌（3D Spatial TextToy）
> 融合原型：`#09 3D Parallax` + `#36 Ambient Aurora` + `#22 Thermal Feed`
- 在 **SCP-914 精加工间**、**核弹井控制室**、**地表撤离点** 放置悬浮 `TextToy` + 半透明 `PrimitiveObjectToy` 背板：
  - 914 启动时全息牌实时显示档位（超精加工/精细）+ 进度流光条，加工完成瞬间缩放弹跳提示。
  - 轻收容毒气倒计时实时在区域入口悬浮呼吸警示。

---

## 3. 核心架构与目录设计

```text
scpsl-motion-plugin/
├── DESIGN.md                       # 本架构设计文档
├── hud-simulator.html              # 1:1 SCP:SL 视野 HUD 动效模拟器（可直接预览）
└── src/
    ├── MotionLabSL.csproj          # .NET Framework 4.8 / EXILED 9 + HSM 工程文件
    ├── Plugin.cs                   # 插件生命周期、事件挂钩、玩家管理器注册
    ├── Config.cs                   # 腐竹配置（帧率上限、负载降级阈值、模块开关）
    ├── Core/
    │   ├── Easing.cs               # 工业级缓动函数（EaseOutExpo / SpringOvershoot / Shake）
    │   ├── SpringValue.cs          # 二阶阻尼弹簧数值求解器（真实速度与惯性回弹）
    │   ├── TmpMotionBuilder.cs     # TMP 富文本工具（亚像素进度条、解码器、透明渐变、抖动偏移）
    │   └── PlayerMotionHost.cs     # 单玩家动画协程调度、脏检查、HSM 图层管理与自动降频
    └── Modules/
        ├── DynamicIslandModule.cs  # 顶部灵动岛（增援/核弹/击杀/079 多态切换）
        ├── RoleRevealModule.cs     # 开局角色解码 + 错峰目标入场 + 打字机简报
        ├── KeycardScanModule.cs    # 刷门权限扫描成功/失败阻尼抖动反馈
        └── Spatial914Display.cs    # 3D TextToy 全息状态板示例
```

---

## 4. 性能、网络带宽与防冲突保障（生产上线关键）

1. **为什么不会卡服 / 不会把玩家踢掉？**
   - **静止态 0 发包**：只有当某个模块存在活跃补间（`IsAnimating == true`）或数据变化时才标记 `isDirty = true` 并更新 HSM Hint。
   - **自适应帧率节流（Dynamic Tick Scaling）**：
     - 在线人数 `≤ 25`：`12 Hz`（约 83ms/帧）
     - 在线人数 `26–45`：`8 Hz`（约 125ms/帧）
     - 在线人数 `> 45`：`6 Hz`（约 166ms/帧）
   - **单帧文本长度预算**：每个活跃组件均使用预分配 `StringBuilder`，严格控制单玩家总 TMP 文本 `< 1.2 KB`，避免 Mirror 序列化 GC 抖动。
2. **多插件兼容性**
   - 所有 HUD 元素统一挂载在 **HintServiceMeow** 的 `PlayerDisplay` 上，并规划固定安全坐标带：
     - 顶部灵动岛：`Y = 30–95`
     - 门禁/动作反馈：`Y = 640–710`（准星下方不遮挡瞄准点）
     - 开局角色解码卡：`Y = 760–940`
     - 右下战术状态：`X = +360, Y = 880`
   - 彻底避开聊天插件（左侧）与官方广播区（顶部最上沿）。
3. **无障碍与硬核玩家照顾**
   - 支持通过 SSS 或控制台指令 `.motion minimal / off / full` 随时降级或关闭个人动效，零强制干扰。

---

## 5. 开发路线图（分 3 期落地）

- **Phase 1（MVP，1–2 天）**：落地 `Core` 引擎 + 顶部灵动岛 + 刷卡扫描反馈 + 开局角色解码入场（即当前骨架已实现的核心能力）。
- **Phase 2（进阶体验，3–4 天）**：接入 SCP:SL 14+ SSS 按键菜单（Elastic Tabs + 个人动效设置）+ 延迟残影血条/受击抖动。
- **Phase 3（生态开放，5–7 天）**：公开 `IMotionApi` 供服内其他插件（商店、自定义角色、技能插件）一行代码调用 `MotionLab.PushIsland(player, ...)` 或 `MotionLab.ShowProgress(player, ...)`，成为整个服务器的统一视觉动效底座！
