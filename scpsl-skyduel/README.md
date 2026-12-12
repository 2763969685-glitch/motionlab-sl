# 云上交锋 · SkyDuel

在 SCP: Secret Laboratory 里驾驶 GOC「自由之鸟」或 Sigma-9「女武神」。一人可挑战电脑，两位玩家可以互相邀请。每局 90 秒，每方 5 格护盾。

## 按专服版本下载

| 专服 | 安装包 | 文档和源码 | 验证情况 |
| --- | --- | --- | --- |
| 14.2.9 · LabAPI 1.1.7.0 | [SkyDuel 14.2.9](release/SkyDuel_SL_14.2.9.zip) | [安装及操作](14.2.9/README.md) | 专服已启动验证，两名服务端假人通过视角切换、命中、机动和退场恢复测试。尚未用两台真人客户端联机 |
| 15.0 Beta · LabAPI 2.0.0-beta.1 | [SkyDuel 15.0 Beta](release/SkyDuel_SL_15.0-Beta.zip) | [安装及版本检查](15.0-Beta/README.md) | 已独立编译，规则和会话离线测试通过。尚未在 15.0 专服实测 |

两个包都带有源码、配置示例和验证记录。每台服务器只安装匹配版本的 `build/SkyDuel.dll`。更新前移出原有同名插件。可以用 [SHA-256 清单](release/SHA256SUMS) 核对下载的安装包。

## 开始飞行

- **本机 14.2.9**　Windows 已安装匹配的专服时，解压后双击 `Local/Start.cmd`。看到 READY 后，用 14.2.9 客户端直连 `127.0.0.1:28781`。脚本仅监听本机。安装路径不同请看[启动器说明](14.2.9/Local/README.md)。
- **普通服务器**　把 DLL 放进对应端口的 LabAPI 插件目录。使用有玩家管理权限的游戏内 RA 输入 `skyduel solo goc` 或 `skyduel solo s9`。双人对战用 `skyduel invite 7 goc`，把 7 换成对方的玩家 ID。受邀者在 30 秒内按 V 或输入客户端命令 `.skyduel join`。
- **独立空战服**　按版本说明启用 `arcade_server: true`。此模式会接管回合并统一玩家角色。机库内按 J 选择自由之鸟，按 K 选择女武神，按 V 邀请或接受另一位飞行员。

用鼠标转向，让机首标记跟住对手。光框变绿后按鼠标左键释放脉冲。按 J 翻滚冲刺，K 减速盘旋，V 切换座舱和跟拍，退格退出。护盾先耗尽的一方落败，时间到时按剩余护盾结算。

设定来源与署名见各版本说明。基于 SCP Wiki 的衍生设定按 [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) 共享。
