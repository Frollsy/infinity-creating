# Infinity/Creating 1.8.1

Windows x64 本地自定义谱面播放器。读取 Vivid Stasis 的 `.vsc`（以及本播放器自己的 `.icc`）谱面，
与 `.vsm` / `.vsp` / 文本 / `cmpf` 脚本，按 Custom Gimmicks 的语义还原演出。完全离线运行。

## 安装与运行

1. 完整解压 ZIP，双击 `InfinityCreating.exe`。
2. 把每首曲子的文件夹放进程序旁的 `Charts/`。曲目文件夹里直接放 `info.json`、各难度的 `.icc`（或 `.vsc`）
   和 `music.ogg`，可选放 `preview.ogg` 作为选曲预览；同难度的 `.vsm`、`.vsp`、字幕文件和图片也放在同一层。
3. 也可以直接把 `.zip` / `.vsp` 曲包丢进 `Charts/`，启动或刷新时自动展开成上面的文件夹结构。
4. 增删曲目后按 F5，或在选曲页点「刷新曲库」。`Charts/` 与原版的 `Custom Songs` 曲库**合并显示**：
   同名曲目合成一条，难度取并集；同一难度两边都有时，`.icc` 优先，其次先扫描的 `Charts/`。

默认主轨 D、F、J、K，bumper 用相邻主轨键；Space 或 Esc 暂停/继续，暂停时 R 重开、Q 返回选曲，都可在设置里改。
存档在程序旁的 `Save/InfinityCreating.json`。

## 曲库来源

- 程序旁的 `Charts/` 永远扫描（在 `Build/` 里运行时还会扫上一级的 `Charts/`）。
- 设置 → **曲库** 可以添加任意谱面文件夹：粘贴完整路径（可带引号）后点「添加」，也能逐个「移除」。
  你自己的文件夹排在 Steam 库之前，同一难度两边都有时以你的文件夹为准。
- Steam 库自动检索：读取 `steamapps/libraryfolders.vdf`（新旧两种 VDF 写法都支持），
  找到各库的 `steamapps/common/vividstasis/Custom Songs` 后并入曲库，不再依赖固定路径。
  改完文件夹或按 F5 会重新扫描；检测不到的安装可以把 `Custom Songs` 手动加进上面的列表。

## 本版（1.8.1）更新

- 选曲后展示曲绘、曲师、当前难度的谱师和曲绘画师。入场动画结束后再加载谱面。
- 加强旧版轨道光柱，补齐旧版背景与击中粒子，修正星星蒙版和 ICE 跳拍预览。
- [更新公告](docs/RELEASE-1.8.1.md) · [ICE 演出编辑指南](docs/GIMMICK-EDITOR.md)

## 1.8.0 的新增（历史）

- ICE 增加图片与文字画布、参数模板、组合预设、批量编辑、工作区记忆和性能显示。
- 支持 Custom Gimmicks 的连续反色、CRT、像素化配置及旧版界面与音符皮肤切换。修正高速度判定位置和旧版长条遮挡。
- 旧版贴图需自行提供至 `Content/Play/Legacy200/`，相关说明见[更新公告](docs/RELEASE-1.8.0.md)。

## 1.7.0 的新增（历史）

设置 → 音频新增「游玩打击音」「ICE 打击音」和共用的「打击音音量」，支持社区自制的 Note 1 / Note 2，并新增 `n2v1` 多频段芯片混音。

ICE 演出编辑器补上时间轴磁吸与边缘滚屏、轨道静音/独奏/锁定、右键菜单、事件跳转、快速复制和独立的音符流速，并优化高密度谱面的预览合成；预览的 Proxy 遮罩、位移噪声与全屏遮盖同步修正。**ICE 暂未完全经过人工测试，建议先备份曲目文件夹。**

[更新公告](docs/RELEASE-1.7.0.md) · [ICE 演出编辑指南](docs/GIMMICK-EDITOR.md)

## 1.6.0 的新增（历史）

内置编辑器正式命名为 **ICE（i/c editor）**。选曲后点击「ICE · 编辑当前难度」→「GMK 编辑」，即可在时间轴上对照音符与波形编辑演出，调整参数曲线、批量修改片段并实时预览。设置 → 游玩新增三种判定样式与独立的底部文字开关，调整连击缓动、延迟校准和设置布局，优化高速切换封面时的首玩性能。

## 1.5.0 的新增（历史）

- **透视相机**。用 `cam3d` 开启玩法层透视，无需声明 proxy。支持动态视角、平移、推拉、三轴旋转、缩放和自定义旋转中心。轨道底图随视野延伸，音符按镜头可见范围绘制。
- **全屏反色**。用 `fx_invert` 控制包含 HUD 在内的最终画面。写入 `1` 开启，`0` 关闭，其他值保留上一有效状态。
- **HUD 显示修复**。镜头移动和翻转时，分数、EX、曲名和难度标记保持完整。
- **选曲流畅度**。封面异步加载，缩略图在显卡上生成。快速滚动和连续搜索时优先处理当前可见的曲目，复用已有的筛选和排序结果。

### 试试透视相机

将下列内容写入难度对应的 `.vsm`。轨道会绕默认判定线后仰，保持四拍后回正。

```text
!obj:obj_custom_gimmick
0,0,linear,1,1,cam3d,-1
0,0,linear,36,36,campivoty,-1
0,0,linear,65,65,camfov,-1
0,4,linear,0,50,camrotx,-1
8,4,linear,50,0,camrotx,-1
12,0,linear,0,0,cam3d,-1
```

## 1.4.2 的新增（历史）

- **曲包导入**。选曲页新增「导入曲包」：直接选 `.zip` 或 ZIP 格式的 `.vsp`。也可以把曲包文件丢进程序旁的
  `Charts/`，启动或刷新曲库时自动展开。解包后就是普通曲目文件夹（`info.json`、谱面、音频、曲绘、`cmpf/` 都在），
  可以在制谱器里继续改。单曲包、多曲合集、外面多套了一层目录的导出包都认；同名文件夹自动改名成 `名称 (2)`，
  不会覆盖已有曲目。
- **重复导入安全**。同一个曲包再导一次按内容 SHA-256 识别：谱面、音频里你改过的内容原样保留，
  只把缺失的 `songpack_info.json` 补回去。带 `../` 路径穿越、或只有制谱工程文件（`vs-chart.json`）的压缩包会被拒绝，
  失败时曲库不变、`Charts/` 里不会留下半成品目录。旧 Windows 曲包里用 GBK 存的目录名也能正确还原。
- **曲包筛选**。选曲页的「曲包 · … ▾」按钮或 `P` 键打开曲包列表：全部曲目 / 未分类 / 每个曲包，
  每项显示名称、描述和上下渐变色条（同名曲包右侧标出 ID）。曲目详情里也会显示所属曲包。
- **`global.vsm` 兜底**。曲目文件夹里的 `global.vsm` 现在作为该曲目所有难度的 VSM 兜底（原来只认大写 `GLOBAL.vsm`），
  难度自己的 `.vsm` 仍然优先。选曲界面与游玩用的是同一套查找规则。
- **制谱器打击音音量**。编辑器左侧新增独立音量滑块（0–100）。此前固定为音乐音量的 65%，所以总是偏小；
  现在与音乐音量解耦，把歌调小声也能听清打击音。
- **制谱器音画延迟补偿**。试听时判定线、伴奏、打击音现在对齐：播放头按「混音时间 − 延迟」绘制，
  延迟首次打开编辑器时取设置里标定好的「判定偏移 + 视觉偏移」，没标定过就用 DSP 缓冲估算；
  滑块可在 0–250 ms 之间微调并自动保存。按 `Space` 从光标处起播不再整段回跳。

## 1.4.1 的新增（历史）

- **Steam 曲库自动检索**：读取 `steamapps/libraryfolders.vdf`（新旧两种 VDF 写法都认），
  把每个库的 `steamapps/common/vividstasis/Custom Songs` 并入曲库，不再依赖固定路径。
- **设置 → 曲库**：添加/移除任意谱面文件夹（粘贴完整路径即可，可带引号），添加后立即重扫。
  你自己的文件夹排在 Steam 库之前，同名难度以你的为准；`Custom Songs` 装在非常规位置的，
  直接把那个文件夹加进来就行。
- 程序旁的 `Charts/` 仍然永远扫描，行为不变。

## 1.4.0 的新增（历史）

- **内置制谱器**。主菜单的「新建谱面」支持导入 OGG 和曲绘，选曲页的「编辑当前难度」支持打开现有谱面。
  编辑器支持 Chip、Hold、Bumper、地雷、宽条、BPM 点和时间组，也能保留草稿并从光标位置试玩。
- **制谱操作**。用 `1`–`4` 选音符宽度，`Q` / `W` / `E` 切换 Strict、地雷和 Hold，`Ctrl+S` 保存。
  普通滚轮向上前进、向下后退，`Ctrl+滚轮` 调流速，`Alt+滚轮` 切分音。
- **试听打击音**。按 `Space` 试听，打击音与伴奏共用一个 DSP 时钟。编辑器左侧可切换打击音。
  音效文件位于 `Content/Play/editor-hit.wav`。

## 1.3.2 的新增（历史）

- **宽 Bumper（Custom Songs Mod）**：`.vsc` / `.icc` 新增 type `9` / `10`（3 宽 / 4 宽，普通）、
  `11` / `12`（同形状的 strict）与 `13` / `14`（同形状的地雷）。命中判「任意一个覆盖列被按下」，
  一根条在一次按下里只会被判一次；地雷完全按原版 mine 的躲雷规则判（见下面「宽 Bumper」一节）。
- **宽条专用的 gmk 通道 `ind7` / `ind8` / `ind9`**（IC 扩展）：按形状分开的逐条轨道（3 宽左 / 3 宽右 / 4 宽），
  支持 `xoffsetindN`、`xoffsetindbN`、`yoffsetindN`、`yoffsetindbN`、`scrollindN`、`notealpindN`、`fieldrotindN`
  以及 `...groupM` 组级形式（`fieldrotindN` 只有全局形式，组级旋转用 `fieldrotgroupN`）。
  这些值只作用于对应形状的宽条，普通 note 与 bumper 完全不受影响。
- **`fx_posterize` 移到 `fx_glow` 之后**：色阶不再被发光冲掉，因此它现在作用于整帧（含 HUD），
  与之前几版的行为不同。
- **斜切（`slash_anycol` / `lr_slash`）恢复应有宽度**：合成到 RenderTexture 之后，反相材质的混合把
  目标 alpha 清成 0，只剩抗锯齿边缘，看起来像一条细线；改成只反相 RGB、保留 alpha 后恢复正常粗细。
- **结算界面标题乱码修正**：标题曾是一段 GBK 编码往返后的字符串（显示成「缁撶畻」），现已改回「结算」。
- 宽条贴图的轴心改为落在「条本体」上（而不是整张图的外接框），3 宽左/右不再各偏约 4 px；
  strict 帧的资产名修正为 `_3sl` / `_3sr` / `_4`。

## 1.3.1 的新增（历史）

- **`set_resolution`**：CSGMK 的渲染分辨率倍率，取值四舍五入后夹在 1..8。IC 的渲染面是 1280×720，
  所以 **1（默认）就是现在的 720p**，2 是 1440p，以此类推；不写这条轨道的谱面外观与之前完全一致。
  代理相关纹理（抓取/合成/背景/后处理）会按倍率重建。
- **`fieldrot` / `fieldrotind0..6` / `fieldrotgroupN`**（IC 扩展）：把音符层绕判定线中点旋转，正值顺时针，
  不做 360 归一；逐轨与时间组增量相加。轨道底图、判定线、HUD 不动，判定与滚动不受影响。
- **命中特效与音符同源**（IC 扩展）：火花、钻石尘、判定框统一从同一个锚点函数取坐标——x 跟随音符
  （含 `xoffset` 系），y 取音符的**零误差位置**（`yoffset` 谱面跟着偏移，但手打早/晚不会上下漂，
  hold tick 各按自己的 tick 时间），朝向随 `fieldrot` 角度。
- **`angelstar_checker_col`**（IC 扩展）：十进制 `0xRRGGBB` 控制 angelstar checker 的染色，默认红 `16711680`。

## 1.3.0 的新增（历史）

- **曲库双来源合并**：程序旁 `Charts/` 与原版 `Custom Songs` 都读，同名曲目合并成一条、难度取并集；
  音频、预览、封面各取先找到的一份，`cgmk_config.json` / `jacket[N].png` 也按两个目录依次查找。
- **`.icc` 谱面扩展名**：给本播放器写的谱面用 `.icc`（内容与原版 `.vsc` 完全相同，只是扩展名），
  `.vsc` 继续识别。同一难度两种文件都存在时以 `.icc` 为准——同一文件夹内、以及跨来源之间都是这个规则；
  同扩展名时先扫描的 `Charts/` 优先。`info.json` 的 `audio_id` / `preview_id` 现在也会生效（例如 `music2.ogg`）。
- **选曲界面歌曲预览**：光标落到曲目上就播 `preview.ogg`，没有该文件时回退 `music.ogg`；
  循环播放、音量跟随「音乐音量」、切歌硬切、离开选曲界面立即停止并释放解码内存。
- **延迟校准界面**（设置 → 游玩 → 偏移矫正）：先测判定偏移再测视觉偏移。0.5 秒一拍、5 拍一循环，
  在第 4 拍按键采样，取最近 8 次平均并向下取整写入「判定偏移」/「视觉偏移」；第一阶段有声、第二阶段只看扫条。
- **界面与原版对齐**：新增「特效偏移」（只推 gmk 时间轴，不动音符与判定）、选曲界面 CHIP/TECH/STREAM/CHORD/BURST/GIMMICK
  六维面板（优先读原版 `.stats_custom` 缓存，逐字一致）、暂停/结算风格统一与 FC/AC 提示、
  连击显示内容与判定统计与评级预估、FC/AC 指示灯、autoplay 位置、底部信息栏与 exscore。

## 1.2.0 的新增（历史）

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

支持的组级字段：`xoffset`、`yoffset`、`xoffsetb`、`yoffsetb`、`noterot`、`fieldrot`（增量）；
`notealp`、`scrollspeed`、`velocity`（倍率）；以及带车道的
`xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6`、`notealpind0..6`、`scrollind0..6`（同样规则）。

## 宽 Bumper（3宽 / 4宽）

自定义谱面除了原有类型，还认 Custom Songs Mod 的宽 bumper：`type 9` 是横跨三列的条（`lane 0` 靠左 `0,1,2`、
`lane 3` 靠右 `1,2,3`），`type 10` 横跨全部四列；`type 11` / `12` 是同样两种形状的 strict 版本，
`type 13` / `14` 是同样两种形状的**地雷**。按住**任意一个覆盖列**的键即可命中，不需要按满。

```vsc
1000,9,0       // 3宽靠左
1600,9,3       // 3宽靠右
2200,10,0      // 4宽
2800,11,0      // 3宽靠左，strict
3400,13,0      // 3宽地雷靠左
4000,14,0      // 4宽地雷
```

普通宽条用 bumper 的宽松窗口、命中一律 A.CRITICAL；strict 宽条按 CRIT/GREAT/GOOD 分档（与 timing bumper 一致）。
地雷沿用原版 mine（type 6/7）的规则：在它前方 35 ms 内按住**任意一个覆盖列**就算踩中判 MISS，
那段时间内覆盖列都没被按住则判 A.CRITICAL；判定发生在它自己的时间 +35 ms，autoplay 自动躲开。
一次按键只判一个 note：宽条之间、以及宽条与原版 bumper / 普通 note 之间都按「谁的时间更早」归属，
不会一次按键连判两根（3 宽左/右本来就共享中间两列，bumper 轨道又与相邻两列按键共用输入）。
宽条还有自己的 gmk 通道，一个形状一条：`ind7`（3 宽左）、`ind8`（3 宽右）、`ind9`（4 宽），
每条都支持 `xoffsetindN` / `xoffsetindbN` / `yoffsetindN` / `yoffsetindbN` / `scrollindN` / `notealpindN` /
`fieldrotindN`（前六个可加 `group<id>` 后缀），只作用于对应形状的宽条，普通 note 和 bumper 完全不受影响。
火花、钻石尘与判定框落在宽条正中，判定框宽度按覆盖列数放大。素材沿用原 mod 的资产名
（`sp_note_bumper_3l/3r/4`、strict 用 `sp_note_bumper_timing_normal_3sl/3sr/4`），放在 `Content/Play/` 即可；
地雷用 `sp_note_bumper_3b/4b`（也接受 `sp_note_bumper_mine_normal_3b/4b` 这套命名）；
缺图时回退程序化色块。写法与边界见随包 `docs/VSC-WIDE-BUMPER.md`。

## 当前可用的 GMK

`.vsm` 行格式为 `beat,duration,ease,from,to,name,proxy`：全局轨最后一列写 `-1`，逐 proxy 轨写具体编号。
下表是播放器已接入的字段，`0..6` / `1..7` 表示每个合法编号都有对应字段；部分对象专用效果还要求谱面声明对应的 `!obj`。

| 类别 | 已接入的字段 |
| --- | --- |
| 滚动与音符 | `scrollspeed`、`velocity`、`scrollind0..6`、`wave`、`driven`、`freeze`、`drawuntil`、`beat`、`noterot`、`fieldrot`（IC 扩展：整个音符层绕判定线中点旋转，正值顺时针）、`notealp`、`notealpind0..6` |
| 全局与逐轨偏移 | `xoffset`、`yoffset`、`xoffsetb`、`yoffsetb`、`xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6`、`fieldrotind0..6`（IC 扩展：逐轨旋转增量） |
| 宽条专用（IC 扩展） | 槽位 `7/8/9` = 3 宽左 / 3 宽右 / 4 宽，各有 `xoffsetindN`、`xoffsetindbN`、`yoffsetindN`、`yoffsetindbN`、`scrollindN`、`notealpindN`、`fieldrotindN`，只作用于对应形状的宽 bumper，可加 `group<id>` 后缀 |
| Boost | `boost_time`、`boost_distance`、`boost_timeind0..6`、`boost_distanceind0..6` |
| 轨道、HUD 与播放 | `bgalph`、`holdoverlayalpha`、`uialpha`、`hide_combo`、`jumpto_beat`、`jumpto_s`、`playspeed` |
| Proxy 平移、缩放与旋转 | `pra`、`prx`、`prxb`、`prxc`、`prxd`、`pry`、`pryb`、`pryc`、`pryd`、`przm`、`przmb`、`przmc`、`przx`、`przy`、`prrx`、`prry`、`prrz`、`prrzb`、`prsx`、`prsy`、`rotdir` |
| Proxy 裁切、透视与反馈 | `prcl`、`prcr`、`prct`、`prcb`、`prtrX`、`prtrY`、`prtrD`、`hom`、`proxyblackbg` |
| Proxy 深度（IC 扩展） | `prz`：单个 proxy 离合成平面的深度（像素，正 = 推远），合成时按 `D/(D+prz)` 做透视缩放并从远到近绘制；`0` 与旧版完全一致 |
| Proxy 波形与蒙版 | `shxa`、`shya`、`shxs`、`shys`、`shxp`、`shyp`、`shcl`、`shcr`、`shct`、`shcb`、`shfl`、`shfr`、`shft`、`shfb` |
| 内置 MPF 参数 | `prvib`、`spinradius`、`spinradiusx`、`spinradiusz`、`spiny`、`fakezy`、`fakezyb`、`float`、`wiggly` |
| 主画面滤镜 | `gray`、`barrel`、`barrel2`、`hdistort`、`vdistort`、`fish`、`vig`、`bloom`、`abx`、`aby`、`barrelabx`、`barrelaby`、`glitchamp`、`glitchoffset`、`uhnoise`、`posx`、`posy`、`sina`、`sinp`、`sino`、`cosa`、`cosp`、`coso`、`tana`、`tanp`、`tano`、`twx1..4`、`twy1..4`、`twa1..4`、`twr1..4` |
| 房间与颜色滤镜 | `fx_glow`、`fx_particleglow`、`fx_contrast`、`fx_film`、`fx_underwater`、`fx_chroma_distort`、`fx_edge`、`fx_posterize`、`fx_posterize_vis`、`fx_twirl`、`fx_zoom`、`fx_colorise_col_rgb`、`fx_colorise_col_alpha`、`fx_colorise_intensity`、`fx_hue_hue`、`fx_hue_saturation`、`recolor`、`fx_red`、`fx_red_intensity` |
| 曲绘、背景与粒子 | `custom_jacket`、`plaudite_jacket`、`ditortedBG_alp`、`ditortedBG_col_rgb`、`BG_ditortScale`、`BG_ditortAmount`、`particle_alpha`、`particlexpower`、`particleypower`、`rainbow`、`pburstleft`、`pburstright`、`pburstspeed`、`plaudite_pburst` |
| 星星 | `starspawner_timer`、`starspd_low`、`starspd_high`、`starspd_multiplier`、`active_startrans`、`startrans_alpha`、`active_starchgcol`、`starchgcol_alpha`、`starchgcol_up_rgb`、`starchgcol_down_rgb` |
| 网格、侧线与棋盘 | `angelstar_checker_alpha`、`angelstar_checker_mode`、`angelstar_checker_set`、`angelstar_checker_col`（IC 扩展：十进制 `0xRRGGBB`，默认红 `16711680`）、`df_grid_alpha`、`df_grid_bottom`、`df_grid_col`、`df_grid_top`、`df_sideline`、`df_sideline2`、`df_sideline_alpha`、`df_whitebg` |
| 侧条、斩击和烟花 | `unraveling_sidething`（也支持 `sides`）、`astellion_sidething`、`apocalypse_sidething`（也支持 `apocalpyse_sidething`）、`lr_sides_blue`、`lr_sides_red`、`lr_sides_rev_blue`、`lr_sides_rev_red`、`slash_anycol`、`slash_anycol_new`、`set_slash_col`、`slash_anycol_close_time`、`lr_slash`、`lr_slash_col`、`lr_slash_color`、`lr_slash_close_time`、`sc_firework`、`sc_firework_color` |
| 皮肤、覆盖与闭幕 | `changeskin`、`chorus_greenleft_overlay`、`wflash`、`cover1`、`cover2`、`cover3`、`static`、`sg_endblip`、`sg_endblip_destroy` |
| RAM 专用 GUI | `planea`、`texta`，以及编号直接拼在字段后的 `imga1..7`、`imgx1..7`、`imgy1..7`、`imgzm1..7`、`imgzmb1..7`、`imgzmx1..7`、`imgzmy1..7`、`imgrz1..7` |
| 00 专用 GUI | `blipalpha`、`blipzoom`、`satal`、`satx`、`saty` |
| 时间组扩展 | 上表字段中的 `xoffset`/`yoffset`/`xoffsetb`/`yoffsetb`/`noterot`/`fieldrot`/`notealp`/`scrollspeed`/`velocity` 可加 `group<id>` 后缀；`xoffsetind0..6` 这类逐轨形式同样支持（`fieldrotindNgroupM` 除外，加载时会警告） |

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
- 宽 bumper 只有普通 / strict / 地雷三种语义，没有「strict 的地雷」这种组合；也不随镜像翻转（本播放器没有 mirror 开关）；
  同拍与普通 note 重叠时不做仲裁，按谱面作者的约定处理；宽地雷与普通 mine 一样只看按住状态，不吃按下边沿。
- 时间组只做「速度 / 长条密度 / 假 note」：没有每组独立判定窗口，没有每组独立 BPM 或拍相位（块内 type 3 会被拒绝）；
  组级视觉只有 gmk 的数值轨道，没有每组 tint / 层级 / 皮肤属性。
- 组级 gmk 支持整组和车道 × 组；`boost_timeind0group3` 这类未列入白名单的组合会警告并忽略。
- 假 note 不参与判定、combo、准确率、分数和物量，也不会挡住同轨真 note。
- `.vsm` 里 mod 名带前导 `!` 的行是被注释掉的停用行；写在前奏起点之前的行（如 `-100`）也不会触发。
- 脚本的全局变量只覆盖常用项；没有档案系统，`rscore` / `money` / `highest_class` 恒为 0、`battery` 恒为 100；
  实例变量支持 `cc.song_speed`、`cc.currentbeataccurate`、`cc.mod_*`、`cc.timings` 等常用项。
- `add_judge_cnt` 会同步计数、准确率与 combo，但不更新原版的 x_accuracy 与 pace 显示；`good` 判定按原版规则不增加 combo。
- 代理房间以 1280×720 渲染，最终按窗口缩放；原版 `set_resolution` 一类画布倍率不提供。
- 校准界面用的是程序内置节拍器（1.0/1.5 kHz 短音），不是原版的 SE 素材；取样与平均逻辑与原版一致。
- 选曲预览由 Unity 整段解码，首次起播有 0.1–0.3 秒延迟，快滚列表时有 0.2 秒稳定等待；原版是流式播放。
- `.icc` 与 `.vsc` 内容格式相同，只是扩展名；原版 `.stats_custom` 缓存按谱面字节校验，改名不影响命中。
- 打击特效与音符同源（IC 扩展）：`xoffset` 系与 `fieldrot` 系都会带着火花、钻石尘和判定框一起走；特效 y 取音符的**零误差位置**（准点判定时的高度，`yoffset` 谱面会跟着音符偏移，但手打早/晚不会让它上下漂，hold tick 各自按自己的 tick 时间取），x 跟随音符；判定框与粒子朝向随 `fieldrot` 角度。
- `set_resolution` 调整的是代理渲染面（1280×720 × 倍率）；不经过代理的帧仍按窗口分辨率渲染，所以它的观感收益主要体现在使用 proxy 的谱面。
- `n2v1:` 芯片扩展最多 8 段，需要 48 kHz 单声道的 Note 2 样本；社区自制的 Note 1 / Note 2 已随发行包附带。

详见随包的 `THIRD_PARTY_NOTICES.txt`。
