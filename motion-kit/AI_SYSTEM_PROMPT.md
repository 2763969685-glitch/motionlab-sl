# AI UI Motion Rules (可粘贴至 .cursorrules / CLAUDE.md / AGENTS.md)

在生成或修改任何前端界面时，遵循以下动效与微交互工程规范，让界面拥有商业级手感而非僵硬模板：

## 1. 动效设计三原则
1. **功能优先、克制使用**：动效用于提供即时反馈、建立空间层级、引导视觉焦点，不要给页面加无意义的持续抖动或廉价弹窗动画。
2. **拒绝默认 `linear` / `ease`**：
   - 元素进场 / 展开：`cubic-bezier(0.16, 1, 0.3, 1)`（快进慢停，自然阻尼）
   - 弹性回弹 / 开关 / 标签滑块：`cubic-bezier(0.34, 1.56, 0.64, 1)`（轻量过冲）
   - 按钮按压反馈：`110ms` 内 `scale(0.965)`，松手弹性恢复
3. **只动画 GPU 合成属性**：优先使用 `transform`、`opacity`、`clip-path`、`filter`，避免频繁触发布局重排的 `width`、`height`、`top`、`left`。

## 2. 推荐微交互映射表
- **主 CTA 按钮**：`Press Scale (0.965)` + 轻度磁吸或边框流光（Border Beam）
- **卡片 / 列表项**：悬停微浮（`translateY(-3px)`）+ 光标聚光灯（Spotlight）+ 首次加载错峰入场（Stagger `50ms`）
- **Tab / 分段控制器**：弹性滑动指示器（Shared-layout sliding pill）
- **异步提交按钮**：`Idle -> Spinner -> Checkmark Morph`，避免页面硬刷新
- **AI 生成态**：思考胶囊（Rotating Conic Border）+ 流式打字机呼吸光标
- **表单错误**：输入框红色微光 + 420ms 阻尼水平抖动（Shake）
- **数据变化**：数字滚动递增（Odometer / CountUp）替代生硬跳变

## 3. 无障碍与性能底线
- 必须提供 `@media (prefers-reduced-motion: reduce)` 降级。
- 动效时长控制在：微反馈 `100–200ms`，组件过渡 `240–360ms`，复杂形态变化 `400–580ms`。
- 引入本地 `motion-tokens.css` 与 `motion-kit.js`，优先复用 `--mk-ease-spring`、`--mk-ease-out`、`data-mk="magnetic ripple"` 等声明式能力。
