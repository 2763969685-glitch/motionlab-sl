# 轮回 · 轨道站与摆渡号

**先打开 [离线 3D 查看器](Viewer/Orbital07.html)。** 用新版浏览器打开这一个文件就可以看两套装配、两套 SL 简模和分离动画，支持鼠标和触摸。按 **M** 切换载具，**G** 比较同一视角的高模与 SL 简模，**3** 跟随投放舱，**空格** 播放。按 **0** 复位。[更多操作](Viewer/README.md)

![ORBITAL-07](Renders/Approach.png)
![FERRY-02](Renders/Ferry02.png)

<a id="六份-blender-工程"></a>

## 展示资源

[全部渲染图](Renders/) · [装配查看器](Viewer/Orbital07.html) · [投放舱动画](POD-01.mp4)

公开版提供 GLB、渲染图、分离动画与两套服务端工程。原始 Blender 工程和建模脚本未随展示版发布。

## 单独使用模型

| GLB | 网格 | 三角面 | 材质 | 动作 |
| --- | ---: | ---: | ---: | --- |
| [Orbital07.glb](Orbital07.glb) | 47 | 320,068 | 17 | 六爪松开，舱沿 +Z 分离 9 米，回收并锁定 |
| [Ferry02.glb](Ferry02.glb) | 14 | 145,534 | 18 | 两侧导轨移开，舱沿 −Y 下降 5 米，再复位 |
| [POD-01.glb](POD-01.glb) | 3 | 56,024 | 14 | 独立静态舱体，接口平面为原点 |

两套整机都包含舱体。GLB 使用米、+Y 向上，Blender 中 +Z 向上。两段装配演示各 8 秒，每秒 24 帧。1、17、41、105、121、173、193 帧依次对应对接、解锁、出舱、分离到位、返回、捕获、闭锁。193 为循环端点。[8 秒舱体近景视频](POD-01.mp4) 是轨道站的 192 帧无声循环。

## 放到 SL 测试服

按版本只装一份插件，不需要把 GLB 或 Blender 工程放进服里。

| 服务端 | 安装件 | 说明 |
| --- | --- | --- |
| 14.2.9 · LabAPI 1.1.7 | [Orbital07_SL14.dll](release/Orbital07_SL14.dll) | [14.2.9 安装与编译](LabAPI-14.2.9/README.md) |
| 15.0 Beta · LabAPI 2.0.0-beta.1 | [从源码编译 Orbital07.dll](LabAPI/Orbital07.csproj) | [15.0 Beta 安装与编译](LabAPI/README.md) |

停服时将对应 DLL 放入测试服的 `LabAPI/plugins/<端口号>/`，启动后用具备玩家管理权限的存活角色在开阔区域打开游戏内 RA。输入 `orbital07 show` 展示站体，或 `orbital07 ferry` 展示运输舰。用 `orbital07 release` 分离、`orbital07 dock` 收回、`orbital07 status` 查状态。切换前用 `orbital07 clear` 清理。启动插件不会自动生成模型。

默认比例为 0.12。轨道站宽约 8.48 米，摆渡号长约 5.76 米。两种模型互斥，附近玩家可见，无碰撞、无乘坐功能。游戏插件用原生几何件重建外形，仅移动投放舱父节点。单程为 2.4 秒。两种展示各有两个额外的隐藏根节点。查看器为方便同视角比较，采用高模的 8 秒时间线。[站体简模](Renders/SL-Approach.png) 和 [舰体简模](Renders/SL-Ferry02.png) 是清单的几何模拟。

**验证范围**　两个版本均完成 Release 编译。14.2.9 通过 71 项离线断言，15.0 Beta 通过 66 项。15.0 Beta 编译时的 UnityEngine.CoreModule 与 CommandSystem.Core 引用取自本地 14.2.9 开发包。尚未在真实专服和客户端验证兼容性、光照、遮挡与网络负载。本次没有部署到任何服务器。

<a id="编辑与重建"></a>

## 工程参考

- [SL 14.2.9 工程](LabAPI-14.2.9/) · [SL 15.0 Beta 工程](LabAPI/)
- [仓库和两组参考的对应关系](References.md) 记录了本次使用的代码版本、模型约定、动作和取景依据。
