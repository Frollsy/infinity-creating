# Infinity/Creating 1.0.0

Windows x64 本地自定义谱面播放器，支持 Vivid Stasis 的 `.vsc` 谱面和下列 GMK。可离线运行。

## 安装与运行

1. 完整解压 ZIP，双击 `InfinityCreating.exe`。
2. 将每首曲目的文件夹放进程序旁的 `Charts/`。每首曲目的文件夹应直接包含 `info.json`、难度对应的 `.vsc` 和 `music.ogg`。同难度的 `.vsm`、`.vsp`、文本和图片随曲包放置。
3. 添加或修改曲包后按 F5，或在选曲页点「刷新曲库」。启动时程序优先读取含有曲目子目录的 `Charts/`，其次使用开发预设的 Custom Songs 路径。

默认主轨为 D、F、J、K，bumper 使用相邻主轨键。Space 或 Esc 暂停/继续，暂停时 R 重开、Q 返回选曲。可在设置中改键。存档位于程序旁的 `Save/InfinityCreating.json`。

## 当前可用的 GMK

`.vsm` 常用格式为 `beat,duration,ease,from,to,name,proxy`。普通全局轨用最后一列 `-1`，逐 proxy 轨用具体编号，例如 `0`。下列清单列出播放器接入的字段，索引写法表示每个合法编号均有对应字段。部分对象专用效果还要求谱面声明对应的 `!obj`。

| 类别 | 已接入的字段 |
| --- | --- |
| 滚动与音符 | `scrollspeed`、`velocity`、`scrollind0..6`、`wave`、`driven`、`freeze`、`drawuntil`、`beat`、`noterot`、`notealp`、`notealpind0..6` |
| 全局与逐轨偏移 | `xoffset`、`yoffset`、`xoffsetb`、`yoffsetb`、`xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6` |
| Boost | `boost_time`、`boost_distance`、`boost_timeind0..6`、`boost_distanceind0..6` |
| 轨道、HUD 与播放 | `bgalph`、`holdoverlayalpha`、`uialpha`、`hide_combo`、`jumpto_beat` |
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
| VSP 图片 | `imgx_<id>`、`imgy_<id>`、`imgxtime_<id>`、`imgytime_<id>`、`imgrot_<id>`、`imgscalex_<id>`、`imgscaley_<id>`、`imgscaleytime_<id>`、`imgcolrgb_<id>`、`imgalp_<id>`、`imgidx_<id>` |
| 旧版文本 | `textX`、`textY`、`textrot`、`textalp`、`textscale`、`textcolhex`、`col_convertion` |
| 按 ID 的文本 | `textX_<id>`、`textY_<id>`、`textX_<id>b`、`textY_<id>b`、`textrot_<id>`、`textalp_<id>`、`textscale_<id>`、`textcolrgb_<id>`、`textsep_<id>`、`textmaxwidth_<id>`、`textalignh_<id>`、`textalignv_<id>` |

内置 `mpf` 逐帧动作有 `quake`、`spin3D`、`wiggle` 和 `swirl`。00 / Tutorial 路径支持 `spinProxyZero`、`spinProxyOne` 和 `spinProxies`。RAM 路径识别名称中的 `@195@`、`@472@` 和 `@981@` 兼容标记。VSP 的图片 ID 来自图片声明。文本 ID 来自 `<difficulty>_text_<id>.txt`，旧版使用 `<difficulty>_text.txt`。

### 配置与素材

- `changeskin` 需要在曲包的 `cgmk_config.json` 或难度专用的 `<difficulty>_cgmk_config.json` 设置 `"ENABLE_SKIN_CHANGE": true`。第二个值选择 `0` normal、`1` stopmotion、`2` extendnova、`3` stargazers。
- `prtrD` 写在具体 proxy 上。启用 `"NEW_PRTRX_CALCULATION": true` 后，`prtrX/Y` 以角度计，`prtrD` 默认 320。零物距保留余弦压缩。
- `fx_chroma_distort` 的默认值是 `0.01`，`0` 会使画面变黑。`fx_posterize_vis` 控制 `fx_posterize` 的开关。`sg_endblip_destroy` 清除闭幕后保留的黑屏。
- 发行包使用程序图形及系统字体。要启用本地兼容素材，可把已有素材放进程序旁的 `Content/Play/`、`Content/Play/NoteSkins/`、`Content/Play/JacketMasks/` 和 `Content/Fonts/`，并保留原文件名。原版曲包、音频和导出贴图由本地提供。
- 换肤、Allison 渐变、RAM/00 专用 GUI、内建曲绘及部分侧条、星星、遮罩和静态叠图依赖对应贴图。缺少素材时会按效果使用占位、简化显示或跳过绘制。闭幕在缺少贴图时仍可铺黑和清除，完整收拢需 `sp_sg_endblip_0.png`。
- Chroma、underwater、扭曲背景与 film 可用程序生成的噪声运行。加入原噪声纹理后可使用对应的原采样纹理。`-placeholder` 可强制使用占位皮肤。

VSV 滚动扭曲、VSP 图片斜切（`imgskewx` / `imgskewy`）、自定义 MPF 脚本和其他未列出的 GMK 仍属于兼容范围之外。部分原版专用对象及图层顺序存在差异。

详见随包的 `THIRD_PARTY_NOTICES.txt`。
