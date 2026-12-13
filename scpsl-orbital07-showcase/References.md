# 参考与设计取舍

## 两组画面

[Jasper 的九张 Blender 建模图](https://www.douyin.com/note/7718415715507003042) 同时展示空间站的全貌与近景，也展示了机械表正反面。ORBITAL-07 采用可单独检查的双翼桁架和分区机环。六个扇区的铭牌、刻度、护板之间的暗缝和内侧分度轴承都由几何生成。每片光伏翼的正面有 12 × 26 个电池单元，纹理由程序生成。

[小恒队长HX 的十五页科幻创作合集](https://www.douyin.com/note/7718390444304561279) 里有细长舰体的两面线稿、尖塔城市和蓝灰色高楼间的飞船。摆渡号的舰首与尾舱以大面积切面为主，中间留出桁架和下挂空间。线稿由同一模型的两组正交视图绘制。进港图采用低机位，桥上工作人员为远处的船体提供尺度参照。没有嵌入原作照片、作者标识或游戏网格。

## MotionLab SL 代码阅读记录

参考版本为 [2763969685-glitch / motionlab-sl，提交 63e68c4](https://github.com/2763969685-glitch/motionlab-sl/tree/63e68c42ca228204706d84a0a37de678f53b8c2a)。这个版本有 116 个跟踪文件。可按下表定位功能。

| 仓库区域 | 与本次建模的关系 |
| --- | --- |
| 根目录、motion-kit | 总览页统一切换作品，示例与动效令牌给出过渡曲线、减弱动效和交互反馈。查看器保留显式播放、复位与键盘操作。 |
| b-end | 交互式 HUD 页面、后台以及三段示例视频采用时间轴和精简预览。这里用同一播放进度对齐高模与服务器清单。 |
| scpsl-motion-plugin | PlayerMotionHost 分离日常界面和轮回剧场。SAMSARA_UI_SPEC 给出 ORBITAL-07、POD-01、格陵兰 SITE-02、陶瓷白、钛灰、蓝与青色发光。SamsaraCinematicHudModule 的自动轨道站阶段长 7 秒。这次另做 8 秒往返检查动作，没有接管原剧场时间线或玩家视角。 |
| scpsl-049-nightwatch | 服装和帽子的独立 GLB 与游戏中绑定的几何外观分开生成。这里沿用米制、Y 向上、Z 向前的导出习惯，刚性机构用节点变换，保留独立舱体文件。 |
| scpsl-skyduel | 两版 Kit、Sky、Session、测试及发布包展示了父节点、本地坐标、可见标志、场景清理和版本分离。插件把站体或舰体放在一个根下，另一个根只移动投放舱，离开时逆序回收。 |

[轮回设定](https://github.com/2763969685-glitch/motionlab-sl/blob/63e68c42ca228204706d84a0a37de678f53b8c2a/scpsl-motion-plugin/SAMSARA_UI_SPEC.md) 提供了名称和情境。机环分区、空间站比例、运输舰、两种释放机构与港城场景由本项目设计。SCP 基金会与机动特遣队设定参见 [SCP Wiki · Task Forces](https://scp-wiki.wikidot.com/task-forces)。相关 SCP 衍生设定沿用 [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/)。查看器内含 [Three.js 许可](Viewer/THREE-LICENSE.txt)。
