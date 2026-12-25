# NightWinter V18（GOC 急袭入场动画 · 私有观众隔离版）

面向 SCP:SL 14.2.9（LabAPI 1.1.7.0）的 GOC 急袭小组高帧率三维入场演出插件，含精修版 80 边同心环 + 雷达扫描 + 45 刻度外拨盘 + 锁定光环图标组装动画，支持 **观众私有下发（旁观者 0 生成、0 干扰）** 与 **GocSkills 5.0.0 自动桥接**。

## 版本说明

- `14.2.9/Entry/NightWinter.dll`：标准入场配乐版（5,850 帧，40 席实测 6.07 Mbps / 1,394 pps / 0 丢包；4+36 混服 36 名旁观者 0 生成 / 0 丢包）。
- `14.2.9/Full/NightWinter.dll`：完整尾奏配乐版（15,305 帧，部署落地后继续流式播放尾奏）。

## 管理员指令（需 `PlayersManagement` 权限）

- `gocentry status`：查看运行模式、观众数、私有隔离与 GocSkills 桥接状态。
- `gocentry play [playerIds...]`：正式服模式下对指定观战/Tutorial 玩家手动放映。
- `gocentry stop`：立即中止当前演出并完整回收物件、扬声器与租约。

详细实测报告与数据清单见 `checks/v18/` 与 `SHA256SUMS.txt`。

> **公开仓库说明**：`release/NightWinter.dll` 与 `release/GOC-NightWinter-V18-Silent.zip` 为不含版权配乐的公开静音版构建（完整保留 3D 入场、精修图标组装、观众私有隔离与 GocSkills 5.0.0 自动桥接）；如需嵌入本地配乐，运行 `.\build.ps1 -ManagedDir <Managed目录> -TrackFile <Entry.opusframes|Full.opusframes>` 即可。
