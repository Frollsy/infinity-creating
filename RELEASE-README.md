# Infinity/Creating 1.2.0

Windows x64 本地自定义谱面播放器。读取 Vivid Stasis 的 `.vsc` 谱面与 `.vsm` / `.vsp` / 文本 / `cmpf` 脚本，
按 Custom Gimmicks 的语义还原演出。完全离线运行。

## 安装与运行

1. 完整解压 ZIP，双击 `InfinityCreating.exe`。
2. 把每首曲子的文件夹放进程序旁的 `Charts/`。曲目文件夹里直接放 `info.json`、各难度的 `.vsc` 和 `music.ogg`；
   同难度的 `.vsm`、`.vsp`、字幕文件和图片也放在同一层。
3. 增删曲目后按 F5，或在选曲页点「刷新曲库」。启动时优先读 `Charts/`，没有曲目时才回退到开发用的 Custom Songs 路径。

默认主轨 D、F、J、K，bumper 用相邻主轨键；Space 或 Esc 暂停/继续，暂停时 R 重开、Q 返回选曲，都可在设置里改。
存档在程序旁的 `Save/InfinityCreating.json`。

## 本版（1.2.0）新增

- **`.vsc` 时间组（timinggroup）**：aff 式语句块，支持每组独立的滚动速度（`speed`）、长条密度（`density` /
  `density(ms,bpm)`）和假 note（`noinput`，只画不判定、不计物量）。组号用 `id=` 显式声明，支持 `//` 注释；
  手写语法见随包的 `docs/VSC-TIMINGGROUP.md`，制谱器实现见 `docs/VSC-TIMINGGROUP-SPEC.md`。
- **组级 gmk 轨道**：在 `.vsm` 里用 `xoffsetgroup3`、`notealpind2group3` 这类名字对单个时间组做时间轴动画。
  支持整组和「车道 × 组」两层；未带后缀的轨道仍是全局值，组轨道叠加在全局上（偏移是增量，透明度/滚动是倍率）。
  引用了不存在的组会在加载时警告。
- **cmpf 对齐修正**：`!` 注释行不再从旁路生效；`array_push`/`array_insert`/`array_sort`/`struct_get_names`、
  `set_judge_timing` 的边界与返回值对齐参考实现；`get_game_var_global`/`get_game_var_instance` 扩充了常用变量；
  脚本错误/缺失脚本会弹出对话框；`slash_anycol` 可由脚本用 `set_mod_val` 驱动；新增语料 `.vsmpf` 静态扫描诊断。
- **Allison 覆盖层**：`chorus_greenleft_overlay` 现在按原版做 8-bit 分档烘焙（normal → Allison 混合），
  不再只是整体染色。

## 时间组（timinggroup）

`.vsc` 里用块声明一组 note 的局部规则：

```vsc
0,3,0,b:120
timinggroup(id=1, speed=1.4, density=240){
  1000,0,0
  density(2500,480)
  3000,2,1,4200
};
timinggroup(id=2, noinoput, speed=-0.75){
  5000,0,2
};
```

- `id`：组号 1..99、全谱唯一；不写时自动分配。`.vsm` 的 `...groupN` 引用它。
- `speed`：本组滚动倍率，负数为反向；与全局 `scrollspeed`/`scrollind`/`velocity` 相乘。
- `density`：本组长条 tick 的默认 BPM；块内 `density(ms,bpm)` 可以随时间改密度，只影响长条 tick 数。
- `noinput`（别名 `noinoput`、`fake`）：本组只画不判定，不计 combo/准确率/分数/物量。
- 块不能嵌套；块内不能写 type 3（BPM）行；`//` 注释可用。

组级 gmk 示例：

```vsm
0,0,linear,0,40,xoffsetgroup1,-1       // 组 1 整组右移
0,4,linear,0,0.5,notealpgroup2,-1     // 组 2 淡到 0.5
0,0,linear,2,2,scrollind0group2,-1    // 组 2 的 lane 0 滚动再乘 2
```

支持的组级字段：`xoffset`、`yoffset`、`xoffsetb`、`yoffsetb`、`noterot`（增量）；
`notealp`、`scrollspeed`、`velocity`（倍率）；以及带车道的
`xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6`、`notealpind0..6`、`scrollind0..6`（同样规则）。

## 当前可用的 GMK

`.vsm` 行格式为 `beat,duration,ease,from,to,name,proxy`：全局轨最后一列写 `-1`，逐 proxy 轨写具体编号。
下表是播放器已接入的字段，`0..6` / `1..7` 表示每个合法编号都有对应字段；部分对象专用效果还要求谱面声明对应的 `!obj`。

| 类别 | 已接入的字段 |
| --- | --- |
| 滚动与音符 | `scrollspeed`、`velocity`、`scrollind0..6`、`wave`、`driven`、`freeze`、`drawuntil`、`beat`、`noterot`、`notealp`、`notealpind0..6` |
| 全局与逐轨偏移 | `xoffset`、`yoffset`、`xoffsetb`、`yoffsetb`、`xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6` |
| Boost | `boost_time`、`boost_distance`、`boost_timeind0..6`、`boost_distanceind0..6` |
| 轨道、HUD 与播放 | `bgalph`、`holdoverlayalpha`、`uialpha`、`hide_combo`、`jumpto_beat`、`jumpto_s`、`playspeed` |
| Proxy 平移、缩放与旋转 | `pra`、`prx`、`prxb`、`prxc`、`prxd`、`pry`、`pryb`、`pryc`、`pryd`、`przm`、`przmb`、`przmc`、`przx`、`przy`、`prrx`、`prry`、`prrz`、`prrzb`、`prsx`、`prsy`、`rotdir` |
| Proxy 裁切、透视与反馈 | `prcl`、`prcr`、`prct`、`prcb`、`prtrX`、`prtrY`、`prtrD`、`hom`、`proxyblackbg` |
| Proxy 波形与蒙版 | `shxa`、`shya`、`shxs`、`shys`、`shxp`、`shyp`、`shcl`、`shcr`、`shct`、`shcb`、`shfl`、`shfr`、`shft`、`shfb` |
| 内置 MPF 参数 | `prvib`、`spinradius`、`spinradiusx`、`spinradiusz`、`spiny`、`fakezy`、`fakezyb`、`float`、`wiggly` |
| 主画面滤镜 | `gray`、`barrel`、`barrel2`、`hdistort`、`vdistort`、`fish`、`vig`、`bloom`、`abx`、`aby`、`barrelabx`、`barrelaby`、`glitchamp`、`glitchoffset`、`uhnoise`、`posx`、`posy`、`sina`、`sinp`、`sino`、`cosa`、`cosp`、`coso`、`tana`、`tanp`、`tano`、`twx1..4`、`twy1..4`、`twa1..4`、`twr1..4` |
| 房间与颜色滤镜 | `fx_glow`、`fx_particleglow`、`fx_contrast`、`fx_film`、`fx_underwater`、`fx_chroma_distort`、`fx_edge`、`fx_posterize`、`fx_posterize_vis`、`fx_twirl`、`fx_zoom`、`fx_colorise_col_rgb`、`fx_colorise_col_alpha`、`fx_colorise_intensity`、`fx_hue_hue`、`fx_hue_saturation`、`recolor`、`fx_red`、`fx_red_intensity` |
| 曲绘、背景与粒子 | `custom_jacket`、`plaudite_jacket`、`ditortedBG_alp`、`ditortedBG_col_rgb`、`BG_ditortScale`、`BG_ditortAmount`、`particle_alpha`、`particlexpower`、`particleypower`、`rainbow`、`pburstleft`、`pburstright`、`pburstspeed`、`plaudite_pburst` |
| 星星 | `starspawner_timer`、`starspd_low`、`starspd_high`、`starspd_multiplier`、`active_startrans`、`startrans_alpha`、`active_starchgcol`、`starchgcol_alpha`、`starchgcol_up_rgb`、`starchgcol_down_rgb` |
| 网格、侧线与棋盘 | `angelstar_checker_alpha`、`angelstar_checker_mode`、`angelstar_checker_set`、`df_grid_alpha`、`df_grid_bottom`、`df_grid_col`、`df_grid_top`、`df_sideline`、`df_sideline2`、`df_sideline_alpha`、`df_whitebg` |
| 侧条、斩击和烟花 | `unraveling_sidething`（也支持 `sides`）、`astellion_sidething`、`apocalypse_sidething`（也支持 `apocalpyse_sidething`）、`lr_sides_blue`、`lr_sides_red`、`lr_sides_rev_blue`、`lr_sides_rev_red`、`slash_anycol`、`slash_anycol_new`、`set_slash_col`、`slash_anycol_close_time`、`lr_slash`、`lr_slash_col`、`lr_slash_color`、`lr_slash_close_time`、`sc_firework`、`sc_firework_color` |
| 皮肤、覆盖与闭幕 | `changeskin`、`chorus_greenleft_overlay`、`wflash`、`cover1`、`cover2`、`cover3`、`static`、`sg_endblip`、`sg_endblip_destroy` |
| RAM 专用 GUI | `planea`、`texta`，以及编号直接拼在字段后的 `imga1..7`、`imgx1..7`、`imgy1..7`、`imgzm1..7`、`imgzmb1..7`、`imgzmx1..7`、`imgzmy1..7`、`imgrz1..7` |
| 00 专用 GUI | `blipalpha`、`blipzoom`、`satal`、`satx`、`saty` |
| 时间组扩展 | 上表字段中的 `xoffset`/`yoffset`/`xoffsetb`/`yoffsetb`/`noterot`/`notealp`/`scrollspeed`/`velocity` 及其 `ind0..6` 形式，可加 `group<id>` 后缀 |

内置 `mpf` 逐帧动作有 `quake`、`spin3D`、`wiggle`、`swirl`。00 / Tutorial 路径支持 `spinProxyZero`、`spinProxyOne`、`spinProxies`，
RAM 路径识别名称里的 `@195@`、`@472@`、`@981@` 标记。VSP 图片 ID 来自图片声明，文本 ID 来自 `<difficulty>_text_<id>.txt`
（旧版 `<difficulty>_text.txt`）。

### 配置与素材

- `changeskin` 需要曲包的 `cgmk_config.json`（或 `<difficulty>_cgmk_config.json`）里 `"ENABLE_SKIN_CHANGE": true`。
  第二个值 0 normal、1 stopmotion、2 extendnova、3 stargazers。
- `jumpto_beat`、`jumpto_s`、`playspeed` 受 `"ENABLE_MUSIC_CONTROL"` 控制，默认开启；关掉后谱面的跳转与变速一律忽略。
- `prtrD` 写在具体 proxy 上。`"NEW_PRTRX_CALCULATION": true` 时 `prtrX/Y` 以角度计、`prtrD` 默认 320，零物距保留余弦压缩。
- `fx_chroma_distort` 默认 `0.01`，写 `0` 会让画面发黑；`fx_posterize_vis` 控制 `fx_posterize` 开关；`sg_endblip_destroy` 清掉闭幕后残留的黑屏。
- 发行包使用程序内置图形与系统字体。要启用本地兼容素材，把素材放进程序旁的 `Content/Play/`、`Content/Play/NoteSkins/`、
  `Content/Play/JacketMasks/`、`Content/Fonts/` 并保留原文件名。原版谱面、音频和导出贴图由本地提供。
- 换肤、Allison 渐变、RAM/00 专用 GUI、内建曲绘及部分侧条/星星/遮罩/静态叠图依赖对应贴图，缺图时按效果占位、简化或跳过。
- Chroma、underwater、扭曲背景与 film 可用程序生成的噪声运行；放入原噪声纹理后使用原采样。`-placeholder` 强制使用占位皮肤。

## 自定义 MPF 脚本（cmpf）

曲包目录下的 `cmpf/` 放脚本，文件名 `[难度].[名字].vsmpf`；`GLOBAL.[名字].vsmpf` 是所有难度的兜底，同名难度文件优先。
`.vsm` 的 `mpf` 段用 `起始拍,结束拍,脚本名` 声明区间：进入区间跑一次 `::Init::`，区间内每帧跑 `::Main::`，离开区间那一帧跑 `::Finish::`。

块标记必须独占一行，取 `::Init::` / `::Main::` / `::Finish::` / `::MetaData::`，其中 `::Main::` 必须存在。
`::MetaData::` 之前或其中可以写 `# NAME = VALUE`：

- `#RISK_LEVEL` = `SAFE` / `RISK` / `HIGH_RISK` / `CRITICAL_RISK`（默认 `SAFE`）
- `#MAX_LOOP_TIMES` = 正整数（默认 65536，按每层循环计）
- `#REFRESH_ON_EACH_RUN` = `true` / `false`（默认 `true`；`false` 时重新进入区间不清变量）

白名单函数：

| 类别 | 函数 |
| --- | --- |
| 数值、字符串、数组、结构 | `sin`、`cos`、`tan`、`abs`、`floor`、`ceil`、`min`、`max`、`clamp`、`to_str`、`str_cat`、`array_create`、`array_sort`、`array_length`、`array_push`、`array_pop`、`array_insert`、`array_contains`、`struct_create`、`struct_get`、`struct_set`、`struct_exists`、`struct_get_names` |
| 随机与缓动 | `random`、`irandom`、`random_set_seed`、`ease` |
| 房间数值 | `set_mod_val`、`set_mod_val_at`、`get_mod_val`、`tween_mod_val`、`tween_mod_val_at`、`register_mod`（仅 `::Init::`） |
| 回调 | `call_callback_mod`、`call_callback_mod_at` |
| 输入 | `input_lane_check`、`input_lane_check_pressed`、`input_lane_check_released`、`input_keyboard_check_key`、`input_check_mouse`、`mouse_wheel_up`、`mouse_wheel_down`、`get_mouse_pos` |
| 判定与分数 | `get_judge_cnt`、`add_judge_cnt`、`get_combo`、`get_max_combo`、`get_score`、`get_score_ex`、`set_judge_timing`、`reset_judge_timing` |
| 全局变量 | `get_game_var_global`、`get_game_var_instance` |
| 调试 | `short_msg`（屏幕消息，最多 4 条、3 秒）、`write_log` |

`call_callback_mod` / `call_callback_mod_at` 的名字必须是回调型 gimmick：`recolor`、`jumpto_beat`、`jumpto_s`、`playspeed`、
`changeskin`、`df_sideline2`、`angelstar_checker_set`、`plaudite_pburst`、`sc_firework`、`sc_firework_color`、`sg_endblip`、
`sg_endblip_destroy`、`unraveling_sidething`、`astellion_sidething`、`apocalypse_sidething`、`lr_sides_blue`、`lr_sides_red`、
`lr_sides_rev_blue`、`lr_sides_rev_red`、`slash_anycol`、`slash_anycol_new`、`lr_slash`，以及脚本自己 `register_mod` 过
或谱面确实写过的轨道。

权限按函数档位检查：`add_judge_cnt`、`set_judge_timing`、`reset_judge_timing` 需要 `#RISK_LEVEL = HIGH_RISK`，
`get_game_var_global` / `get_game_var_instance` 需要 `RISK`，不够就抛 `PermissionError`；`register_mod` 只能出现在 `::Init::`。

`input_keyboard_check_key(状态, 键码)` 用 GameMaker 的键码：0 按下、1 抬起、2 按住；`vk_shift` 16、`vk_space` 32、
方向键 37..40、`vk_f1..vk_f12` 112..123、字母数字用 `ord()`（`ord("M")` 77、`ord("0")` 48）。
播放器会把它翻译成实际按键，所以 `(2,16)` 就是 Shift 按住。

脚本写入在每帧最后生效：先按时间轴刷新，再跑脚本，所以脚本能盖住当帧的时间轴值；只有当时间轴这一帧仍在写某个键时才会被夺回
（补间收尾那一帧也算）。

日志：`write_log` 写 `log_mpf.[谱面].[难度].log`，脚本错误写 `mpfruntime.[谱面].[难度].log` 并在屏幕弹出
`script [名字]: [类型] at line N.`。脚本报错后会被停用，直到区间重新进入。定位行号看
`[Infinity/Creating] cmpf script <名字>:[类型] at line N.`。

## 已知差异与限制

- `.vsv` 变速仍按恒等映射处理并给出告警；未列出的 GMK 不在兼容范围内。部分原版专用对象与图层顺序存在差异。
- 时间组只做「速度 / 长条密度 / 假 note」：没有每组独立判定窗口，没有每组独立 BPM 或拍相位（块内 type 3 会被拒绝）；
  组级视觉只有 gmk 的数值轨道，没有每组 tint / 层级 / 皮肤属性。
- 组级 gmk 支持整组和车道 × 组；`boost_timeind0group3` 这类未列入白名单的组合会警告并忽略。
- 假 note 不参与判定、combo、准确率、分数和物量，也不会挡住同轨真 note。
- `.vsm` 里 mod 名带前导 `!` 的行是被注释掉的停用行；写在前奏起点之前的行（如 `-100`）也不会触发。
- 脚本的全局变量只覆盖常用项；没有档案系统，`rscore` / `money` / `highest_class` 恒为 0、`battery` 恒为 100；
  实例变量支持 `cc.song_speed`、`cc.currentbeataccurate`、`cc.mod_*`、`cc.timings` 等常用项。
- `add_judge_cnt` 会同步计数、准确率与 combo，但不更新原版的 x_accuracy 与 pace 显示；`good` 判定按原版规则不增加 combo。
- 代理房间以 1280×720 渲染，最终按窗口缩放；原版 `set_resolution` 一类画布倍率不提供。
- 目前没有图形化制谱器；时间组需要手写，语法与边界见随包 `docs/` 下的两份文档。

详见随包的 `THIRD_PARTY_NOTICES.txt`。
