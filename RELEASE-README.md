# Infinity/Creating 1.1.0

Windows x64 本地自定义谱面播放器。读取 Vivid Stasis 的 `.vsc` 谱面与 `.vsm` / `.vsp` / 文本 / `cmpf` 脚本，按 Custom Gimmicks 的语义还原演出。完全离线运行。

## 安装与运行

1. 完整解压 ZIP，双击 `InfinityCreating.exe`。
2. 把每首曲子的文件夹放进程序旁的 `Charts/`。曲目文件夹里直接放 `info.json`、各难度的 `.vsc` 和 `music.ogg`；同难度的 `.vsm`、`.vsp`、字幕文件和图片也放在同一层。
3. 增删曲目后按 F5，或在选曲页点「刷新曲库」。启动时优先读 `Charts/`，没有曲目时才回退到开发用的 Custom Songs 路径。

默认主轨 D、F、J、K，bumper 用相邻主轨键；Space 或 Esc 暂停/继续，暂停时 R 重开、Q 返回选曲，都可在设置里改。存档在程序旁的 `Save/InfinityCreating.json`。

## 本版（1.1.0）新增

- **自定义 MPF 脚本（`cmpf/`）**：完整的词法/语法/字节码虚拟机、`::Init:: / ::Main:: / ::Finish::` 区间调度、55 个白名单函数、`#RISK_LEVEL` 权限档位、`write_log` 与运行期错误日志、屏幕消息提示。多个第三方谱面（含 blastprocessing、satrun）的脚本已可运行。
- **gimmick 值存储**：所有采样器统一经一层「脚本写入 → 时间轴 → 出厂默认」的读取链，脚本能在每帧最后覆盖任意 gimmick 值，时间轴仍会在自己动画期间夺回控制权。
- **房间脚本回调**：23 个回调型 gimmick 全部可由脚本触发（斩击、烟花、闭幕、侧影、换肤、跳转、变速、随机上色等）。
- **`playspeed` / `jumpto_s` 与 `imgskewx_` / `imgskewy_`**：变速会同时改谱面时钟与音频音高；VSP 图片斜切走 `InfinityCreating/VspSprite` 剪切着色器。
- **输入映射**：脚本里的 `input_keyboard_check_key` 按 GameMaker 键码接收（`vk_shift` 16、`ord("M")` 77、方向键 37..40…），`get_mouse_pos` 返回 320×180 房间坐标，滚轮与鼠标键可用。
- **日志与诊断**：`write_log` 写 `log_mpf.[谱面].[难度].log`，脚本错误写 `mpfruntime.[谱面].[难度].log` 并在屏幕弹出 `script [名]: [类型] at line N.`。

## 当前可用的 GMK

`.vsm` 行格式为 `beat,duration,ease,from,to,name,proxy`：全局轨最后一列写 `-1`，逐 proxy 轨写具体编号。下表是播放器已接入的字段，`0..6` / `1..7` 表示每个合法编号都有对应字段；部分对象专用效果还要求谱面声明对应的 `!obj`。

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
| VSP 图片 | `imgx_<id>`、`imgy_<id>`、`imgxtime_<id>`、`imgytime_<id>`、`imgrot_<id>`、`imgscalex_<id>`、`imgscaley_<id>`、`imgscaleytime_<id>`、`imgskewx_<id>`、`imgskewy_<id>`、`imgcolrgb_<id>`、`imgalp_<id>`、`imgidx_<id>` |
| 旧版文本 | `textX`、`textY`、`textrot`、`textalp`、`textscale`、`textcolhex`、`col_convertion` |
| 按 ID 的文本 | `textX_<id>`、`textY_<id>`、`textX_<id>b`、`textY_<id>b`、`textrot_<id>`、`textalp_<id>`、`textscale_<id>`、`textcolrgb_<id>`、`textsep_<id>`、`textmaxwidth_<id>`、`textalignh_<id>`、`textalignv_<id>` |

内置 `mpf` 逐帧动作有 `quake`、`spin3D`、`wiggle`、`swirl`。00 / Tutorial 路径支持 `spinProxyZero`、`spinProxyOne`、`spinProxies`，RAM 路径识别名称里的 `@195@`、`@472@`、`@981@` 标记。VSP 图片 ID 来自图片声明，文本 ID 来自 `<difficulty>_text_<id>.txt`（旧版 `<difficulty>_text.txt`）。

### 配置与素材

- `changeskin` 需要曲包的 `cgmk_config.json`（或 `<difficulty>_cgmk_config.json`）里 `"ENABLE_SKIN_CHANGE": true`。第二个值 0 normal、1 stopmotion、2 extendnova、3 stargazers。
- `jumpto_beat`、`jumpto_s`、`playspeed` 受 `"ENABLE_MUSIC_CONTROL"` 控制，默认开启；关掉后谱面的跳转与变速一律忽略。
- `prtrD` 写在具体 proxy 上。`"NEW_PRTRX_CALCULATION": true` 时 `prtrX/Y` 以角度计、`prtrD` 默认 320，零物距保留余弦压缩。
- `fx_chroma_distort` 默认 `0.01`，写 `0` 会让画面发黑；`fx_posterize_vis` 控制 `fx_posterize` 开关；`sg_endblip_destroy` 清掉闭幕后残留的黑屏。
- 发行包使用程序内置图形与系统字体。要启用本地兼容素材，把素材放进程序旁的 `Content/Play/`、`Content/Play/NoteSkins/`、`Content/Play/JacketMasks/`、`Content/Fonts/` 并保留原文件名。原版谱面、音频和导出贴图由本地提供。
- 换肤、Allison 渐变、RAM/00 专用 GUI、内建曲绘及部分侧条/星星/遮罩/静态叠图依赖对应贴图，缺图时按效果占位、简化或跳过。闭幕缺图仍可铺黑与清除，完整收拢需要 `sp_sg_endblip_0.png`。
- Chroma、underwater、扭曲背景与 film 可用程序生成的噪声运行；放入原噪声纹理后使用原采样。`-placeholder` 强制使用占位皮肤。

## 自定义 MPF 脚本（cmpf）

曲包目录下的 `cmpf/` 放脚本，文件名 `[难度].[名字].vsmpf`；`GLOBAL.[名字].vsmpf` 是所有难度的兜底，同名难度文件优先。`.vsm` 的 `mpf` 段用 `起始拍,结束拍,脚本名` 声明区间：进入区间跑一次 `::Init::`，区间内每帧跑 `::Main::`，离开区间那一帧跑 `::Finish::`。

块标记必须独占一行，取 `::Init::` / `::Main::` / `::Finish::` / `::MetaData::`，其中 `::Main::` 必须存在。`::MetaData::` 之前或其中可以写 `# NAME = VALUE`：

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

`call_callback_mod` / `call_callback_mod_at` 的名字必须是回调型 gimmick：`recolor`、`jumpto_beat`、`jumpto_s`、`playspeed`、`changeskin`、`df_sideline2`、`angelstar_checker_set`、`plaudite_pburst`、`sc_firework`、`sc_firework_color`、`sg_endblip`、`sg_endblip_destroy`、`unraveling_sidething`、`astellion_sidething`、`apocalypse_sidething`、`lr_sides_blue`、`lr_sides_red`、`lr_sides_rev_blue`、`lr_sides_rev_red`、`slash_anycol`、`slash_anycol_new`、`lr_slash`，以及脚本自己 `register_mod` 过或谱面确实写过的轨道。

权限按函数档位检查：`add_judge_cnt`、`set_judge_timing`、`reset_judge_timing` 需要 `#RISK_LEVEL = HIGH_RISK`，`get_game_var_global` / `get_game_var_instance` 需要 `RISK`，不够就抛 `PermissionError`；`register_mod` 只能出现在 `::Init::`。

`input_keyboard_check_key(状态, 键码)` 用 GameMaker 的键码：0 按下、1 抬起、2 按住；`vk_shift` 16、`vk_space` 32、方向键 37..40、`vk_f1..vk_f12` 112..123、字母数字用 `ord()`（`ord("M")` 77、`ord("0")` 48）。播放器会把它翻译成实际按键，所以 `(2,16)` 就是 Shift 按住。

脚本写入在每帧最后生效：先按时间轴刷新，再跑脚本，所以脚本能盖住当帧的时间轴值；只有当时间轴这一帧仍在写某个键时才会被夺回（补间收尾那一帧也算）。

日志：`write_log` 写 `log_mpf.[谱面].[难度].log`，脚本错误写 `mpfruntime.[谱面].[难度].log` 并在屏幕弹出 `script [名字]: [类型] at line N.`。脚本报错后会被停用，直到区间重新进入。定位行号看 `[Infinity/Creating] cmpf script <名字>:[类型] at line N.`。

## 已知差异与限制

- `.vsv` 变速仍按恒等映射处理并给出告警；未列出的 GMK 不在兼容范围内。部分原版专用对象与图层顺序存在差异。
- VSP 图片的旋转/缩放/斜切走 `InfinityCreating/VspSprite` 着色器，缺该着色器时斜切退化成普通变换并在日志提示。
- `.vsm` 里 mod 名带前导 `!` 的行是被注释掉的停用行；写在前奏起点之前的行（如 `-100`）也不会触发，播放器从 `min(第一个音符 - 1.5s, 0) - 1.5s` 起步。
- 脚本的全局变量只覆盖常用项：`op_autoplay`、`gamefps`、`name`、`rscore`、`money`、`highest_class`、`battery`（没有档案系统，其中 `rscore` / `money` / `highest_class` 恒为 0、`battery` 恒为 100），实例变量支持 `cc.song_speed` 与 `cc.currentbeataccurate`。
- `add_judge_cnt` 会同步计数、准确率与 combo，但不更新原版的 x_accuracy 与 pace 显示；`good` 判定按原版规则不增加 combo。
- 代理房间以 1280×720 渲染，最终按窗口缩放；原版 `set_resolution` 一类画布倍率不提供。
- `chorus_greenleft_overlay` 只做轨道覆盖层与 note 绿色调，不切换成完整的 Allison 皮肤集。

详见随包的 `THIRD_PARTY_NOTICES.txt`。
