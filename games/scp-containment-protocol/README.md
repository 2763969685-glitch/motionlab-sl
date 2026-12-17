# 收容协议 · SCP 基金会

在浏览器打开 `SCP-Archive.html`，或解压源码包后打开 `index.html`。游玩无需安装依赖、联网或启动服务。档案收藏、任务进度、随身装备、通讯和论坛都使用浏览器本地存储。不同浏览器、文件路径或隐私模式下，进度可能无法共享或保留。所有站点和事件均为虚构，帖子只在当前浏览器可见。

## 从开场进入控制室

首次开场自动静音，点击右下角喇叭可开启声音，也可以暂停、跳过或在标题页重播。系统开启减少动态效果时默认直达标题页。进入终端后，点击场景中的菱形标记或底部菜单即可访问各功能。点击代号「渡鸦」查看人员档案，点击功绩点查看明细。设置里可以回到标题页、重播、调整声音或关闭自动开场。

在控制室按 Tab 使用快捷轮盘，按 A、J、B、M、C、T、E、P 可分别进入档案、任务、背包、地图、通讯、论坛、活动和人员界面。按 Esc 返回。

## 调查路线

1. 从「任务档案」打开「无声频段」，查阅 SCP-079。返回任务页前往地图，搭乘专列抵达 Site-15，查看任务并提交。
2. 在「雾中回声」任务中进入背包，装备手电筒，再去 Area-12。通过「证物特写」可播放录音带、指北针和怀表的记录。可点章节、拖动进度条或按空格暂停。
3. 查阅 SCP-049，乘车回到 Site-19，提交「最后的访客」。各任务也可以自行选择顺序。在活动中心领取已完成目标的功绩点。

地图支持切换站内平面和区域线路、标记、定位、缩放和拖动。列车可暂停、拖动和跳过。进度在抵达后更新。通讯终端可以解锁、读信、与预设联系人对话，内部论坛可检索、发帖、回复和收藏。

## 收容档案操作

- 用左右方向键、底部缩略图或在插图上左右滑动来切换项目。
- 数字键 1 到 4 依次打开概览、收容措施、异常特性和附录。
- 按 / 打开检索，可用项目编号、中文名称、英文名和正文关键词。回车打开首条匹配。
- 点击语音简报播放或暂停，点击波形调整进度。键盘焦点在页面空白处时可以按空格控制播放。
- 按 Z 放大插图。点击图片或使用滚轮可缩放，拖动查看细节。按 Esc 关闭弹窗，按 F 切换全屏。
- 打开项目索引底部的「资料来源」即可查看各档案署名与原文。权限等级为界面设定。

## 编辑

- 控制室和导航位于 `station.js` 与 `station.css`。任务、背包与证物在 `field.js`、`field.css`、`reel.js` 中，列车和地图在 `map.js` 与 `map.css` 中，通讯与论坛在 `comms.js` 与 `comms.css` 中。

- 在 `dossiers.js` 修改档案，插图和简报存放在 `assets`，文件名与三位项目编号一致。使用更多项目时需同步调整底部列表的列数、总数及图标映射。
- `style.css` 控制纸张底纹、响应式布局与排版。`archive.js` 绘制刻度盘和图标并处理交互。内嵌宋体使用了字形子集，新增文字若超出字形集，将回退到系统字体。
- 使用 Node.js 运行 `node build.cjs`，即可将素材和代码合成为一个可独立打开的 HTML。
- 语音简报用 Microsoft Huihui Desktop 合成。插图由内置 imagegen 生成，提示词和图像路径见 [插图记录](assets/illustrations.md)。

## 重新渲染开场

离线网页内附 1600×900 小体积开场，也单独提供 1920×1080 版本。两者均长 10.6 秒。金属门使用静态材质，门体、立方体阵列、立体取景框与粒子由 Three.js 渲染。音乐和机械音效由 Python 合成。剧中世界观和新任务为原创同人内容。

如需修改动画，可在项目根目录使用已安装 Edge、Node.js、Python 和 FFmpeg 的环境运行下列命令。浏览器播放现成网页无需执行这些步骤。

```sh
npm install --no-save playwright-core three@0.160.1
python -m pip install numpy
python cinema/sound.py
node cinema/render.cjs
ffmpeg -y -i SCP-Opening.mp4 -vf scale=1600:900 -c:v libx264 -crf 21 -pix_fmt yuv420p -movflags +faststart -c:a aac -b:a 128k assets/opening.mp4
node build.cjs
```

在安装上述开发工具并构建单文件后，可运行 `node cinema/test.cjs 1366 natural` 和 `node cinema/test.cjs 390` 做交互测试。测试使用隔离的浏览器上下文，不访问个人浏览数据。

## 参考与许可

页面的展品布局参考数字7的[《UI界面设计（未上色）》](https://www.douyin.com/note/7719847466753162202)，使用独立绘制的界面、图标与插图。项目资料为 SCP Wiki 虚构条目的中文节选改编，内容包括重新拟定的小标题。

| 原文 | 作者 |
| --- | --- |
| [SCP-049](https://scp-wiki.wikidot.com/scp-049) | Gabriel Jade，djkaktus 与 Gabriel Jade 重写 |
| [SCP-035](https://scp-wiki.wikidot.com/scp-035) | Kain Pathos Crow |
| [SCP-079](https://scp-wiki.wikidot.com/scp-079) | Unknown author |
| [SCP-682](https://scp-wiki.wikidot.com/scp-682) | Dr Gears 与 Epic Phail Spy |
| [SCP-500](https://scp-wiki.wikidot.com/scp-500) | snorlison |
| [SCP-860](https://scp-wiki.wikidot.com/scp-860) 及[探索记录](https://scp-wiki.wikidot.com/document-860-i-and-ii) | Enma Ai，Doctor Photosynthetic 协助 |

徽记根据 Far2 与 Aelanna 设计的 [SCP Foundation 标志](https://scp-wiki.wikidot.com/art:foundation-icons)重绘。SCP 改编内容、插图与演绎版本按 [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/) 共享。字体 Barlow Condensed、Noto Serif SC 与 IBM Plex Mono 使用 SIL Open Font License 1.1，许可文件收录于 `assets`。
