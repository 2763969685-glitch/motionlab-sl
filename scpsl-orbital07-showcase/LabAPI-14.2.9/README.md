# ORBITAL-07 轨道站与 FERRY-02 摆渡号 · SL 14.2.9 · v1.1.0

仅用于 SCP: Secret Laboratory 14.2.9 与 LabAPI 1.1.7.0。停服后，把本目录的 **Orbital07_SL14.dll** 放入测试服 `LabAPI/plugins/<端口号>/`，重启时确认出现 `[Orbital07] 就绪`。只装这一个 DLL，不要同时安装 15.0 Beta 版。清单已嵌入，无需额外插件、模型文件或客户端修改。

在开阔区域用存活角色平视前方，以具备 `PlayersManagement` 权限的账号在游戏内 Remote Admin 输入以下命令。

| 命令 | 作用 |
| --- | --- |
| `orbital07 show` | 分批生成，默认宽 8.48 米，站心在相机前方 6.12 米、上方 0.72 米。可用 `orbital07 show 0.16` 指定 0.10 到 0.20 倍比例。 |
| `orbital07 ferry` | 生成摆渡号，默认长 5.76 米，船体中心在相机水平前方 4.32 米、上方 0.72 米。可加比例参数，如 `orbital07 ferry 0.16`，范围 0.10 到 0.20。 |
| `orbital07 status` | 查看装配进度、比例和对接状态。 |
| `orbital07 release` | POD-01 在 2.4 秒内沿轨道站前轴移动 9 模型米，或从摆渡号腹部垂直下降 5 模型米。默认比例下分别移动 1.08 米和 0.60 米。 |
| `orbital07 dock` | 回收投放舱。允许中途换向。 |
| `orbital07 clear` | 立即删除展示，装配期间同样有效。 |

同服只展示一个模型，换模型前先执行 `orbital07 clear`。无碰撞，附近玩家可见。轨道站有 309 个主体件，摆渡号有 243 个主体件。各自另有 17 个舱体件和 2 个隐藏根节点。实际显示受客户端光照与场景遮挡影响。回合结束或重启、进入等待、服务关闭及插件卸载均会清理。

## 编译与验证

源码使用相邻的 `../LabAPI/` 中的清单、几何代码、命令、装配逻辑和测试。请保留两目录之间的相对位置。构建时 `prepare14.py` 仅在中间目录适配 API 版本和网络状态检查，`Network14.cs` 用 Mirror 网络物件表核对实例。共享源码保持不变。

使用 .NET 10 SDK 和 Python 3，ManagedDir 指向实际 14.2.9 专服目录。项目会检查 LabApi.dll 的版本。

```sh
dotnet build Orbital07_SL14.csproj -c Release -p:ManagedDir="/path/to/SCPSL_Data/Managed"
dotnet run --project tests/Checks14.csproj -c Release
```

输出为 `bin/Release/net48/Orbital07_SL14.dll`。随附版本使用本机 14.2.9 开发引用离线编译，0 警告、0 错误。已核对 LabApi 1.1.7.0、Assembly-CSharp、Mirror、CommandSystem.Core 和 UnityEngine.CoreModule 引用、RA 处理器、权限、物件枚举及内嵌清单。已验证构建会拒绝 LabAPI 2。71 项离线断言通过，涵盖两种模型互斥、水平和垂直运动、权限、回收、异常退出及网络编号复用。**尚未在真实专服和客户端验证。**

设计来源及模型坐标约定见 [共享建模说明](../LabAPI/README.md)。
