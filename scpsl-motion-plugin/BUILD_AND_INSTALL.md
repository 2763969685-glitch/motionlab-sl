# MotionLabSL（LabAPI 1.1.7）成品部署与二次编译指南

## 一、已编译成品位置（直接可用）

成品已通过本机 Visual Studio 2022 Roslyn 编译器在 `Release / x64 / net48` 下完成编译（0 警告、0 错误）：
- 插件成品：`release/MotionLabSL.dll`
- 智能提示文档：`release/MotionLabSL.xml`（供其他插件引用时显示中文 API 注释）
- 外部插件对接手册：`release/API_USAGE.md`

---

## 二、依赖核查结果（已全部理顺）

已自动扫描并适配你本机的 SCP:SL 服务端环境：
- **服务端核心**：`D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed\LabApi.dll` (`1.1.7.0`)
- **Hint 框架**：检测到你服务端 `LabAPI\plugins\global\` 中**已安装 `HintServiceMeow-LabAPI.dll` (`5.5.1.0`)**，插件已编译为 **HSM + 原生双模后端**：
  - 检测到 HSM 时自动以独立槽位挂载到 `PlayerDisplay`，与你服里现有的 `RoundHud.dll`、`LastService.dll`、`LeakEvent.dll` 等插件 **零冲突共存**；
  - 换到未安装 HSM 的服务器时自动降级为内置原生 `SendHint` 多图层合成器，不会报 `FileNotFoundException`。
- **额外依赖 DLL**：**0 个**（无需向 `LabAPI\dependencies\` 复制任何文件）。

---

## 三、安装到服务器

1. 复制 `release/MotionLabSL.dll` 到：
   - 全局生效：`%AppData%\SCP Secret Laboratory\LabAPI\plugins\global\MotionLabSL.dll`
   - 或仅 7777 端口生效：`%AppData%\SCP Secret Laboratory\LabAPI\plugins\7777\MotionLabSL.dll`
2. 重启服务端，看到如下日志即加载成功：
   ```text
   [MotionLabSL] v1.0.0 已启用（渲染后端：HintServiceMeow，上限 12 Hz）。
   ```
3. 进服按 `~` 控制台测试所有动效：
   - `.motion test island` / `nuke` / `079` / `ok` / `deny` / `role` / `dmg` / `toast` / `prog`
   - `.motion full` / `minimal` / `off`（玩家随时切换个人动效档位）

---

## 四、后续修改代码后如何一键重新编译

在本目录执行一条命令即可重新产出 `release/MotionLabSL.dll` 与 `release/MotionLabSL.xml`：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
