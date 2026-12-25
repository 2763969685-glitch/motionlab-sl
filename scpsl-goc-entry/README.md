# GocLive 2.0（GOC 急袭入场动画 B 版 · 私有观众隔离版）

面向 SCP:SL 14.2.9（LabAPI 1.1.7.0）的轻量化无配乐 GOC 入场动画插件，累计创建严格低于 2,000 件（1,919 件，峰值 1,100，结束残留 0），40 席满载实测 **7.69 Mbps / 1,745 pps / 0 丢包**（发包较 1.9 B 降低 56.6%），内置精修版 GOC 图标组装动画、观众私有隔离与 GocSkills 5.0.0 可选自动桥接。

## 安装与配置

1. 仅复制 `plugin/GocLive.dll` 至服务器 LabAPI 插件目录。
2. 默认 `register_with_goc_skills: false`（与 `NightWinter V18` 共存时不抢占桥接）；若以本插件作为唯一急袭入场动画，将其设为 `true` 即可自动对接 `GocSkills 5.0.0`。

## 管理员指令（需 `PlayersManagement` 权限）

- `gocentryb status` / `gocentryb play [playerIds...]` / `gocentryb stop`

详细七分镜 0 差额实测数据见 `results/v20/`，调度器 256/256 校验脚本见 `test/cadence.ps1`。
