# SCP-049 夜巡医师 · v1.12.1

为 SCP: Secret Laboratory 制作的独立 LabAPI 外观插件。风衣保留原版面部和手套，收短了肩片，肩扣向领口内移。披风随步速扬起，横移时向侧面摆动，停步后逐段回落。

[下载 Scp049Skin.dll](https://github.com/2763969685-glitch/motionlab-sl/raw/refs/heads/main/scpsl-049-nightwatch/release/Scp049Skin.dll) · [插件源码](Scp049Skin/) · [服装模型说明](OutfitModel/README.md)

![游戏插件的几何模拟，展示正面、背面、行走和横移](refs/skin-fit-v121.png)

## 安装与试穿

1. 将 [Scp049Skin.dll](release/Scp049Skin.dll) 放入服务端的 `LabAPI/plugins/<端口号>/` 目录。无需安装 MotionLabSL。
2. 启动或重启服务端，在 LabAPI 日志里确认 `SCP-049 Skin` 已加载，版本为 `1.12.1`。
3. 切换为 SCP-049。默认自动穿上风衣并使用兜帽。在客户端控制台输入以下命令可切换外观。

| 命令 | 效果 |
| --- | --- |
| `.049skin preview` | 穿上或收起风衣 |
| `.049skin hat` | 黑色宽檐帽 |
| `.049skin round` | 黑色圆帽 |
| `.049skin hood` | 恢复兜帽 |

插件通过服务端基础几何件表现衣褶和包边。披风不计算布料碰撞，贴墙或大幅度动作时可能穿插。上图为固定姿势下的插件几何模拟。

## 独立高细节模型

[风衣与动态披风](OutfitModel/NightwatchOutfit.glb) · [宽檐帽](HatModel/NightwatchHat.glb) · [收肩前后对照](refs/shoulder-fit-v121.png)

在支持 glTF 2.0 形态键动画的查看器中播放 `Walk and settle`，可以查看披风起步、加速与回落。GLB 仅包含服装和配饰。图中的游戏角色用于试穿对位，服务端插件不会加载这些 GLB 或贴图。

![独立模型试穿，展示风衣、短披肩、肩扣和披风](refs/outfit-v121.png)

## 从源码构建

在此目录运行以下 PowerShell 命令。需要 .NET SDK、.NET Framework 4.8 目标包，以及包含 LabAPI 1.1.7 的专用服务器程序集。将 `$managed` 改为本机服务端的实际路径。

```powershell
$managed = 'D:\SCPSL-Server\SCPSL_Data\Managed'
dotnet build .\Scp049Skin\Scp049Skin.csproj -c Release "-p:ScpslManaged=$managed"
dotnet run --project .\Scp049Skin\Preview\Preview.csproj -- .\refs\shell-try.png
```

仓库中的 DLL 与本机测试服验证的文件一致。该构建的程序集版本显示为 `0.0.0.0`，插件版本由 LabAPI 读取。

**Scp049Skin.dll SHA-256**

```text
3d2f54558f389e48e9bd50f43138a7095f46618c0c617482f79cd6c59a323be4
```
