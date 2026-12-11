# MotionLabSL 外部插件调用接口手册

> 适用于同服务器内其他 **LabAPI 1.1.7** 插件（如技能、商店、自定义角色、事件插件）直接复用 MotionLabSL 的微动效渲染引擎。

---

## 一、在你的其他插件项目中引入接口（编译期引用，零冗余打包）

把编译好的 `MotionLabSL.dll`（与 `MotionLabSL.xml` 放一起可获完整中文智能提示）加入你的插件 `.csproj`：

```xml
<ItemGroup>
  <Reference Include="MotionLabSL">
    <HintPath>路径\MotionLabSL.dll</HintPath>
    <Private>false</Private> <!-- 关键：不要复制到输出目录，运行时由 LabAPI 统一加载 -->
  </Reference>
</ItemGroup>
```

> 运行时请将 `MotionLabSL.dll` 放入 `LabAPI\plugins\global\`（或对应端口目录），它会自动检测同目录下的 `HintServiceMeow-LabAPI.dll` 实现多插件零冲突共存；如无 HSM 则自动降级为内置合成器。

---

## 二、一行代码调用内置动效（`MotionLabApi` 静态门面）

```csharp
using LabApi.Features.Wrappers;
using MotionLabSL.Api;
using MotionLabSL.Modules;

// 0. 检查服务是否在线（可选，所有方法本身也内置空安全保护）
if (!MotionLabApi.IsAvailable) return;

// 1. 顶部灵动岛：给单个玩家推送动态通知
MotionLabApi.PushIsland(
    player,
    IslandState.Reinforcement,
    "⚡ 技能「相位突进」已就绪",
    "按 F4 或使用技能键触发",
    durationSeconds: 3.0f);

// 2. 顶部灵动岛：全服广播事件（如自定义事件/Boss 刷新）
MotionLabApi.BroadcastIsland(
    IslandState.WarheadAlert,
    "⚠ 异常能量波动侦测",
    "重收容区出现高危目标",
    durationSeconds: 4.0f);

// 3. 准星下方：权限/交互扫描成功进度条 或 失败阻尼抖动
MotionLabApi.ShowScanFeedback(player, success: true,  label: "商店购买成功 · 电磁步枪");
MotionLabApi.ShowScanFeedback(player, success: false, label: "积分不足 · 需要 500 积分");

// 4. 底部电影级角色卡：乱码解码 + 错峰目标入场 + 打字机简报
MotionLabApi.ShowRoleBriefing(
    player,
    title: "暗影特工 [CUSTOM ROLE]",
    accentHex: "#A855F7",
    objectives: new[]
    {
        "潜入重收容区窃取机密芯片",
        "避开九尾狐侦查并撤离至地表"
    },
    briefing: "加密链路 // 你的隐身模组已上线。");

// 5. 右侧堆叠通知（最多 3 条弹性堆叠，不打断顶部灵动岛）
MotionLabApi.ShowToast(player, "+50 积分 · 协助队友撤离", "#10B981", durationSeconds: 2.8f);

// 6. 通用亚像素读条（持续传 progress01 = 0.0f ~ 1.0f 即可自动丝滑过渡）
MotionLabApi.ShowProgress(player, id: "revive_cast", label: "正在救援队友", progress01: 0.65f, fillHex: "#38BDF8", autoHideSeconds: 0.8f);
// 读条中止时主动隐藏：
MotionLabApi.ClearProgress(player, id: "revive_cast");

// 7. 手动触发左下角血条受击抖动
MotionLabApi.TriggerVitalsShake(player);

// 8. 读取/修改玩家动效档位，或复用 TMP 格式化工具
MotionQuality q = MotionLabApi.GetPlayerQuality(player);
string bar = MotionLabApi.FormatSubPixelBar(0.73f, cells: 12);
string scrambled = MotionLabApi.FormatScramble("CONFIDENTIAL", 0.5f, seed: 3);
```

---

## 三、进阶：挂载自定义动效组件（`IMotionWidget`）

如果你想把自己的动态 HUD 也交给 `MotionLabSL` 统一做 12Hz 节流、脏检查与 HSM 图层防冲突管理：

```csharp
using MotionLabSL.Api;
using MotionLabSL.Core;

public sealed class SkillCooldownWidget : IMotionWidget
{
    public string SlotId => "myplugin_cooldown";
    public float YCoordinate => 860f;        // HSM 坐标（0=顶，1080=底）
    public float BaseVOffsetEm => -11.5f;    // 无 HSM 降级坐标
    public string Alignment => "right";

    private float _remaining = 5f;
    public bool IsAnimating => _remaining > 0f;

    public void Tick(float dt, int frameIndex)
    {
        _remaining = System.Math.Max(0f, _remaining - dt);
    }

    public string Render()
    {
        if (_remaining <= 0f) return string.Empty;
        string bar = MotionLabApi.FormatSubPixelBar(1f - _remaining / 5f, 8, "#A855F7");
        return $"<size=15><mark=#090D16CC> 冷却中 {bar} {_remaining:0.0}s </mark></size>";
    }
}

// 挂载到玩家（同一 SlotId 重复注册会自动覆盖）：
MotionLabApi.RegisterCustomWidget(player, new SkillCooldownWidget());
// 卸载：
MotionLabApi.UnregisterCustomWidget(player, "myplugin_cooldown");
```

---

## 四、依赖关系一览

| 依赖项 | 类型 | 说明 |
| :--- | :--- | :--- |
| `LabApi.dll` (1.1.7) | 必须（游戏内置） | SCP:SL Dedicated Server 自带 |
| `HintServiceMeow-LabAPI.dll` (5.x) | **可选软依赖** | 检测到则自动启用独立 HSM 图层，和 `RoundHud` 等插件零冲突；未安装则自动回退到原生 `SendHint` 合成器 |
| 外部 NuGet 运行库 | **0 个** | 无需往 `LabAPI/dependencies/` 放任何额外 DLL |
