# GOC 急袭小组 5.0.0（r7 终审放行版）· 48 人大服单插件版

一份 `GocSkills.dll` 同时加载 **单谈判专家（科学家专属 + 特制全 1 级金属卡 + 阵亡即召急袭）**、**四个独立 GOC 职位**、**407 件冰蓝白甲与两级动态 LOD/房间图裁剪**、**动作同步** 及 **奇术增幅协议「白昼」**。面向 SCP:SL 14.2.9（LabAPI 1.1.7.0），**客户端无需安装任何模组或 DLL**。

## 快速安装

1. 停服，移出旧版 `GocWear.dll` / 旧 `GocSkills.dll`（勿与旧白甲共存）。
2. 仅复制 `plugins/GocSkills.dll` 到服务器 LabAPI 插件目录。
3. （可选）如需急袭入场动画，放入配套 `NightWinter.dll`（V18 推荐）或 `GocLive.dll`（2.0 备选），两者均可自动无依赖桥接 `GocSkills 5.0.0`。

## 谈判专家与急袭指令（需 `PlayersManagement` 权限）

| 指令 | 用途 |
|---|---|
| `gocneg status` | 查看谈判专家、急袭、营救与桥接状态 |
| `gocneg start` | 立即从存活科学家里选择本回合唯一谈判专家 |
| `gocneg assign <id>` | 指定某名存活科学家为本回合唯一谈判专家 |
| `gocneg break` | 管理员触发谈判破裂并招募急袭小队 |
| `gocneg deploy` | 跳过等待/入场动画并立即部署急袭小队 |
| `gocneg abort` | 取消尚未部署的谈判/预留事务（仍维持每回合仅 1 名专家锁定） |
| `gockit <id> <1-4\|0\|status\|cancel>` | 手动分配或管理 01 指挥 / 02 奇术师 / 03 守夜人 / 04 先锋 |
| `goclod status \| inspect <id> \| repair <id>` | 查看或强制修复白甲 LOD 观察关系 |

详细实测数据、边界说明与校验清单请见同目录 `Report.md` 与 `SHA256.txt`。

> **公开仓库说明**：`release/GocSkills.dll` 与 `release/GOC-Squad-5.0.0.zip` 为不含版权配乐的公开版构建；如需嵌入本地白昼音轨，运行 `.\build.ps1 -ManagedDir <Managed目录> -TrackFile <daylight.opuspack>` 即可。
