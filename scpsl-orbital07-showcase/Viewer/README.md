# ORBITAL-07 与 FERRY-02 离线查看器

把 `Orbital07.html` 保存在本地，用支持 WebGL 2 和 Gzip 解压的新版浏览器打开。文件已包含高模、动画、材质、SL 部件清单和渲染库。无需启动服务器，也无需安装 Blender。手机上请用浏览器打开，部分聊天软件的文件预览会关闭 WebGL 或脚本。

## 看细节

- 点顶部的「轨道站」或「摆渡号」，也可以按 M 切换。页面只在第一次查看模型时解压，切换后会暂停播放并保留时间进度。需要直接查看摆渡号时，在浏览器的本地文件网址末尾加 `#ferry`。
- 鼠标左键拖动旋转，右键拖动平移，滚轮缩放。触屏用单指旋转、双指平移或捏合。
- 按 1 至 4 切换机位。轨道站有全景、机环、投放舱和背面，摆渡号有全景、舰桥、投放舱和舰尾。第三个机位会跟随 POD-01 从站体正面分离，或从摆渡号下方降下。
- 点播放或按空格看分离和回收，拖进度条逐帧观察。按 R 转台，按 0 复位视角和进度。浏览器支持全屏时可按 F。
- 按 G 在高模与 SL 简模之间切换，保留视角与当前进度。对照时，查看器根据游戏插件清单的全尺寸、四元数和色值生成简模，用高模动画驱动舱体，方便对齐观察。**SL 几何预览仅展示部件外形**。灯光和运动时间取自查看器，实际游戏的显示和动作时间请以插件为准。

## 重新打包

在此目录运行 `node build.mjs`。默认读取 `../Orbital07.glb` 和 `../LabAPI/Orbital07.csv`。若 `../Ferry02.glb` 和 `../LabAPI/Ferry02.csv` 同时存在，会合并为双模型版。输出文件名为 `Orbital07.html`。也可用 `node build.mjs 输入.glb 输出.html` 指定路径。GLB 需要内嵌贴图，清单缺失时会隐藏简模切换。重新出模时保留投放舱根节点名 `POD-01`，跟随机位通过该节点取位移。打包脚本仅使用 Node.js 内置模块。

页面结构、控件与样式位于 `layout.html`，镜头、灯光与动画位于 `viewer.js`。Three.js r180 的 MIT 许可见 `THREE-LICENSE.txt`，也已嵌入 HTML。运行库 `engine.min.js` 已随附。只在更新运行库时需要从 `engine.mjs` 重新打包派生文件。

```sh
npm install --no-save --package-lock=false three@0.180.0 esbuild@0.25.9
npx --no-install esbuild engine.mjs --bundle --format=iife --global-name=OrbitalEngine --target=es2021 --minify --outfile=engine.min.js
node build.mjs
```
