# 多客户端原速演出统计口径

每轮使用最后一段 Sampling at 1x、cue-real、objects-real.csv，以及 bandwidth.jsonl 的客户端连接累计发送计数。计数方向为服务器发往各连接，包含背景同步。仅凭这些文件不能证明操作者身份，也不能推算公网带宽、渲染帧率或整服 CPU 占用。

* net-samples.csv 仅保留覆盖 [0,46] 秒所需的最小样本集。relative_ticks 以开演为零，每秒一千万刻度。负值和大于 46 秒的相邻样本仅作插值锚点，role 标为 start-anchor 和 end-anchor。其他窗外行、保留行内的断开连接单列在 net-exclusions.csv。line 为源文件行号，client_records 为该排除项涉及的连接记录数。
* 每个保留时刻要求至少两个已连接客户端。按 session、connectionId、actor 识别稳定连接，检查重复、换人、乱序和计数回退。client 序号按各轮首个保留样本分配，不跨轮配对。两轮人数、分镜和各类型对象数量必须相同。
* net-seconds、net-scenes 和 net-totals 分别按整秒、七段预定时间和全片统计。每张表的 all 已经包含全部客户端，三张表互不相加。累计发送字节与包数在边界线性插值后相减，因此有小数。KiB 为 1024 字节，pps 为每秒包数。峰值取对齐后的一秒区间，峰值秒从零起算，同值取最早一秒。mean_client 为全片合计除以客户端数。
* objects.csv 保留一次原速演出的全部对象。去掉原始网络 ID 前先核验唯一性。object-counts.csv 按物件使用的分镜归组，序号反映分镜台账顺序。最终版真实增减顺序见 lifetime.csv，blocks 不含灯光。show.csv 为该轮 SHOW 和 Sync 计数，检查创建总数、单场峰值及结束时归零。showWorkMs 是插件自身计时段的累计耗时，计时范围按插件定义，不能分摊到各客户端或分镜。
* 当日志提供观众数时，核对开场、演出中和结束时上报的人数与有效连接数。seats.csv 按插件座位序号记录视角与提示写入，检查全程在席和计数之和与 Sync 一致。座位号和连接序号独立。旧版缺少相应日志时 viewers 留空，seat_counts_checked 为 false。
* net-changes.csv 按同一秒、同一分镜或全片合计对比。difference 为 after 减 before，pct 为差额相对 before 的百分数，基数为零时留空。仅对比合计和人均，不推定两轮中的个人对应关系。
* 程序读回导出的明细，用相邻采样增量乘以区间重叠比例独立复算每个区间，核对各客户端、全体、对象、峰值、各组总和、差额及排除项。summary.json 中 checked 为 true 表示检查通过。原始采样间隔限制瞬时峰值精度，records.max_gap_s 报告各轮最大间隔。
