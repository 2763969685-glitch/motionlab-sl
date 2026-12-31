# 猩红之子 · ScarletScion 7.2.2

SCP:SL 14.2.9 服务端演出插件，基于 LabAPI 1.1.7 和 .NET Framework 4.8。49 枚符文分七批从黑星中展开，最后黑星压缩、下坠并在指定落点爆开。演出约两分钟，只有视觉和声音效果，不造成伤害。

## 下载

| 配色 | 安装包 | 可选动画 |
| --- | --- | --- |
| 猩红 | [ScarletScion-7.2.2-Red.zip](release/ScarletScion-7.2.2-Red.zip) | 三环、流火 |
| 黑金原色 | [ScarletScion-7.2.2-Gold.zip](release/ScarletScion-7.2.2-Gold.zip) | 三环、流火 |

两个包都内嵌《日暮》片段，通过游戏原生扬声器播放。玩家无需安装模组。下载后可用 [SHA-256 校验值](release/SHA256SUMS.txt) 核对压缩包。

## 本版变化

- 黑金改用独立的七尖金冠，暗球上的眼纹和裂隙分成琥珀与象牙金两层。试用黑金流火可输入 `scarlet bridge streams`。
- 49 枚符文按各自的飞行阶段错开更新。三环和流火各减少 162 个物件，细化球面眼纹、环首与焰尾。
- 游戏内音乐改为 36 kbit/s 的单声道 Opus，通常每 50 毫秒成批提交。游戏负责实际网络合包。
- [实测报告](实测报告.md)列出 7.0.1 和 7.2.2 的平均带宽、发包峰值和实机帧间变化。需要回退时，旧版安装包仍在 [release](release/) 中。

## 启动

1. 停服后选一个配色，解压并将 `ScarletScion.dll` 放入 `LabAPI/plugins/端口号/`。两版共用插件名和命令，请勿同时加载。
2. 启动服务器，等待回合开始。具有 `PlayersManagement` 权限的管理员可在远程管理命令行或服务端控制台输入 `scarlet bridge rings`，锁定 A 桥中心。
3. 约 13 秒后音乐响起，再过约 1 秒黑星出现。改用 `scarlet bridge streams` 播放流火版。用 `scarlet status` 查询进度，用 `scarlet stop` 中止。

准星选点、坐标落点、音量和 HUD 开关见 [安装与使用](Server/安装与使用.md)。

## 开发与验证

[构建说明](构建.md) · [服务端源码](Server/) · [测试脚本](tests/) · [实测报告](实测报告.md)

两种配色都在本机隔离客户端录制并核对了游戏内音轨。黑金版另做了 40 连接带宽测试，报告中的 50 人数据为推算值。
