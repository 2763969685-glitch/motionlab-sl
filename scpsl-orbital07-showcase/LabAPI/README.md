# ORBITAL-07 轨道站与 FERRY-02 摆渡号 · SL 原生模型 v1.1.0

SL 15.0 Beta / Northwood.LabAPI 2.0.0-beta.1，服务器端插件。可以展示轨道站或运输舰，分别搭载一艘可分离的 POD-01。每个模型有两个隐藏父节点，只有投放舱父节点会移动。

| 模型 | 外观 | 可见件 | 含隐藏节点 |
| --- | --- | ---: | ---: |
| ORBITAL-07 | 白色外环、六根辐条、十二片太阳能板和轴向对接舱 | 326 | 328 |
| FERRY-02 | 扁宽舰首、桁架腰段、双层舰桥、两台主机、四台辅机及下挂舱 | 260 | 262 |

## 安装和试放

停服后把同目录下的 `Orbital07.dll` 放入测试服 `LabAPI/plugins/<端口号>/`。启动后确认日志出现 `[Orbital07] 就绪`。插件内嵌了建模清单，安装只需要这一个文件。没有改动客户端、角色、游戏规则和地图配置。

在游戏内使用有玩家管理权限（`PlayersManagement`）的账号进入开阔处，存活状态下平视前方。在 Remote Admin 控制台输入下表命令，开头不用加点。

| 命令 | 效果 |
| --- | --- |
| `orbital07 show` | 按 0.12 倍生成。站宽约 8.48 米，站心在相机水平前方 6.12 米、上方 0.72 米，舱头朝向操作者。 |
| `orbital07 ferry` | 生成摆渡号。默认全长 5.76 米，船体中心在相机水平前方 4.32 米、上方 0.72 米，侧面对着操作者。 |
| `orbital07 show 0.16` 或 `orbital07 ferry 0.16` | 自选比例，范围 0.10 到 0.20。模型尺寸、距离、抬高量和分离行程随比例变化。 |
| `orbital07 status` | 查看装配进度、对接状态或比例。 |
| `orbital07 release` | 轨道站的舱向前移动 9 模型米，摆渡号的舱垂直下降 5 模型米。完整行程 2.4 秒，默认比例下分别移动 1.08 米和 0.60 米。 |
| `orbital07 dock` | 回到接口。分离和对接中途均能换向。 |
| `orbital07 clear` | 清理模型。装配途中也可使用。 |

两种模型互斥。换模型前先执行 `orbital07 clear`。模型对附近玩家可见，无碰撞，不能进入或乘坐。加载时每次 Unity Update 创建至多 16 个可见件，轨道站需要 21 帧，摆渡号需要 17 帧。展示期间允许管理员离开，模型会保留到主动清理、回合结束、重启、进入等待、服务器关闭或插件卸载。空间不足时会穿墙或被场景遮住，建议先在独立测试服确认负载和视角。

## 清单与坐标

`python3 make_model.py` 生成轨道站清单 `Orbital07.csv`，`python3 make_ferry.py` 生成运输舰清单 `Ferry02.csv`。两者只用 Python 3 标准库，后者复用前者的几何函数。修改清单后要重新编译 DLL。生成器负责尺寸与配色，`Geometry.cs` 负责校验和单位转换，`Station.cs` 负责装配、分离和清理，`Plugin.cs` 负责权限与生命周期。

- `group` 取 `station` 或 `pod`。两个模型都用 `station` 表示静止主体。以米为单位，+Y 向上。轨道站使用站心原点，+Z 指向投放舱。摆渡号的舰首朝 −X、尾部朝 +X，+Z 为近侧。下挂舱中心约在 (−1, −2.95, 0)，分离时仅改变 Y 坐标。
- `name` 为唯一件号。`shape` 取 Cube、Sphere 或 Cylinder。`x,y,z` 为中心。`sx,sy,sz` 为局部轴上的完整尺寸，圆柱沿局部 Y 轴，Unity 单位圆柱高度为 2，所以插件将 sy 除以 2。
- `qx,qy,qz,qw` 为从局部坐标转至站心坐标的单位四元数。`rgb` 为六位十六进制颜色，不带井号。
- Blender 换基后，位置为 `(x,-z,y)`，四元数按 Blender 顺序为 `(qw,qx,-qz,qy)`。本地尺寸变为 `(sx,sz,sy)`，圆柱沿局部 Z。原生件采用纯色，Blender 高模的纹理、照明、曲面及精细附件不会随插件进入游戏。

## 构建与验证

在本目录使用 .NET 10 SDK。将 ManagedDir 指向对应 15.0 Beta 专服的实际目录。

```sh
dotnet build Orbital07.csproj -c Release -p:ManagedDir="/path/to/SCPSL_Data/Managed"
dotnet run --project tests/Checks.csproj -c Release
```

重编输出为 `bin/Release/net48/Orbital07.dll`。随附版本使用官方 Northwood.LabAPI 2.0.0-beta.1 NuGet 包、.NET Framework 4.8 编译。UnityEngine.CoreModule 与 CommandSystem.Core 的编译引用来自本机 14.2.9 开发包，两者的程序集版本均为 0.0.0.0，与 LabAPI 2 引用相符。构建无警告、无错误，产物不引用旧版 Assembly-CSharp 或旧版 LabApi。已核对两份内嵌清单与对应的外部 CSV 字节完全一致。

66 项离线断言通过，覆盖两种模型切换、水平和垂直行程、几何数据、权限、分批装配、可见与碰撞标志、原地对接、分离行程、中途换向、空闲时停止写入、装配失败回滚、回合和卸载清理。测试替身只用于 `tests/Checks.csproj`。**尚未在 15.0 专服或真实客户端验证**，程序集版本相同也不能保证实际宿主兼容。发布文件校验值见 `SHA256SUMS`。

设计参考 [MotionLab SL 的轮回剧场规范](https://github.com/2763969685-glitch/motionlab-sl/blob/main/scpsl-motion-plugin/SAMSARA_UI_SPEC.md) 和 [SkyDuel 的 LabAPI 2 物件分组方法](https://github.com/2763969685-glitch/motionlab-sl/tree/main/scpsl-skyduel/15.0-Beta)。模型几何和光伏板排列由本项目独立生成。
