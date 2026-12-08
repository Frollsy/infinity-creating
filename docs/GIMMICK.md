# Gimmick（演出系统）审查与实施规划

> 依据：本地 `E:\datawintest\笔记_all\CodeEntries` 的原版参考实现观察 + `KuroakiGimmick` 源码（WTFPL）
> + `Custom Songs` 里 71 个真实 `.vsm` 的统计。所有结论都标了出处，便于复核。

---

## 0. 结论摘要（先看这 6 条）

1. **gimmick 不在 `.vsc` 里**。`.vsc` 只有 note 和 BPM；演出指令在同目录同名的 **`.vsm`**，
   由 `load_text_chart`（`CustomSongs.gml:5`）读出来，返回 `{notes, mods}`。
2. **SV（变速）不在 `VELOCITY.map`**。本库 137 张谱里 `VELOCITY.map` 数量 = **0**，
   变速全部来自 `.vsm` 的 `velocity` mod（33 张谱、1387 条）。
3. **语料规模**：71 个 `.vsm`、**46,856 条 mod 指令**；其中 **57 张**用到 note/滚动相关 mod，
   其余是背景/粒子/滤镜（`przmc`、`prx`、`fx_glow`…）占了指令数的大头。
4. **原版有两套滚动实现**（`NoteMods.gml` 与 `csmNoteMods.gml`），在**有 SV 时结果不同**：
   csm 版用 `warpedTime()` 把时间做分段线性变换，标准版直接用 `distance`。
   照抄 KG 而不做 SV 是"看起来对"，一旦有 `velocity` 就会错位。
5. **调度单位是 beat，不是 ms**：所有 mod 以 beat 触发，`duration` 也是 beat，
   换算必须用 **BPM 表 + chartoffset + 三个 offset（timing/visual/gimmick）× song_speed**。
6. 渲染侧真正影响画面的 mod 只有 7 类（按谱数排序）：
   `velocity`(33) > `yoffset`(25) > `noterot`(24) > `beat`(23) > `notealp`(22) >
   `xoffset`(16)/`xoffsetind`(15) > `freeze`(9)；`wave`(17)、`scrollind`(7)、`boost`(4)、`driven`(1)。

---

## 1. 数据来源：三种文件，各管一件事

| 文件 | 内容 | 解析入口 | 我们是否已支持 |
|---|---|---|---|
| `<song>/<diff>.vsc` | 纯 note + BPM 事件（7 种 type） | `load_text_chart`（`CustomSongs.gml:1-66`） | ✅ 137/137 对拍通过 |
| `<song>/<diff>.vsm` | gimmick 指令（mod 时间线） | `load_text_mods`（`CustomSongsGmk.gml:1-108`） | 🟡 已读并接入背景 jacket/粒子透明度与彩虹色；其它演出待接 |
| `<song>/VELOCITY.map` | `start_time,velocity` 触发点 | `LoadScrollVelocity`（`LoadScrollVelocity.gml:1-21`） | ❌（但本库没有这个文件，可不做） |

`.vsc` 的 type 语义（`LoadSong.gml:38-92`）：

| type | 含义 | 关键点 |
|---|---|---|
| 0 | chip | — |
| 1 | bumper | 进 `lanes[4+lane]`，内部类型 4 |
| 2 | hold | `parts = floor(max(0, end-ms-150)/msdelay)`，msdelay = 60000/bpm |
| 3 | BPM | `b:` 值进 `bpmlist`；`start_time` 单位是**秒**，`start_beat` 是累计 beat |
| 6/7/8 | mine / bumper mine / bumper timing | — |

> 本播放器另外支持 Custom Songs Mod 的宽 bumper：type `9` / `10`（3 宽 / 4 宽，普通）、
> type `11` / `12`（同形状的 strict）与 type `13` / `14`（同形状的地雷）。它们不是 gmk，
> 判定与素材口径见 `docs/VSC-WIDE-BUMPER.md`。

> **以前的误解**：我在早期文档里写过"`.vsc` type 9–12 是 CGM 事件"。这是错的——
> 真实语料里 `.vsc` 只出现 type 0/1/2/3/6/7/8，gimmick 全在 `.vsm`。修正见 §6。

---

## 2. `.vsm` 语法（`load_text_mods`，逐行）

```
!obj:obj_custom_gimmick          ← 头部：gimmick 对象
!proxies:13                      ← 头部：proxy 数量
!0:linear,inSine,...             ← 未知头（129 次出现），可安全忽略
<beatSpec>,<dur>,<ease>,<from>,<to>,<mod>,<proxy>
```

`beatSpec` = `start[:end[:inc]]`，`for (i = start; i <= end; i += inc)` 展开（`CustomSongsGmk.gml:75`）。

真实样例（原样摘录）：

```
16:34:17,25,linear,0,0,wave,-1              # beat 16→34、步长 17；25 拍；wave 0→0
40(:55:0.5),0.5,linear,400,0,yoffset,-1     # 显式步长 0.5
71(:104:0.1),0,linear,_,200,yoffset,-1      # from 用 _ = 原值
0,1,linear,-16,475,jumpto_beat,-1           # 回调型 mod（不是数值）
464,19.5,linear,1,0,uhnoise,-1              # 自定义 mod（来自 obj_custom_gimmick）
```

要点：

- `_` → **573613** 哨兵（`CustomSongsGmk.gml:69/73`，`cc_Create_0:137` 里叫 `ORIGINAL_FROM`），
  语义是"取当前值/不关心这个端点"。
- `dur` 单位是 **beat**，换算用 **起始 beat 处的 BPM**（`obj_base_gimmick_Create_0:119`）。
- `ease` 是名字，查 `global.eases`（30 种，`mod_setup.gml:1-75`）。
- `mod` 是名字，查 `global.mods` 权重表；未知名字在真机上是 **throw**（`mod_setup.gml:286`），
  我们应降级为"忽略并记录"。
- `proxy`：`-1` = 直接写 `cc`；`>=0` = 写到 proxy 实例（图像/精灵属性），与 note 无关。
- `mpf` 段：逐帧回调（全库只有 4 处），暂不做。

---

## 3. 运行时模型（`obj_base_gimmick_Create_0:113-149`）

```
每帧 updateMods():
  while (curmod < mods.len && currentbeataccurate >= mods[curmod].b):
      start    = 1000 * TimeFromBPMListAndBeat(bpmlist, mod.b, chartoffset)   # ms
      duration = mod.d * (60000 / GetBPMAtBeat(bpmlist, mod.b))               # beat → ms
      if mod 有回调:  CreateChartCallback(start, cb, duration, v1, v2, ease)
                      + 结束回调 (start + duration)（如果定义了）
      else:           CreateChartTween(start, duration, target, "mod_"+name, ease, v1, v2)
      curmod++
```

Tween 记录（`cc_Create_0:253-260`）：`[target, varHash, ease, [start, from, delta=v2-v1, dur]]`
→ 求值一定是 `value = from + delta * ease(clamp((now-start)/dur))`。

**组件级问题清单**

| 组件 | 细节问题 | 后果 |
|---|---|---|
| 排序 | `modlist` 按 `b` 排序（`Create:48`），`curmod` 只增不减 | 不排序会漏掉"回退"的 mod；按文件行号直接顺序执行是错的 |
| 边界 | `while (beat >= b)` 用 `>=`；区间展开 `i <= beatEnd` | 差一帧就在边界丢/重 |
| 时间换算 | beat→ms 用 BPM 表；`duration` 用**起始 beat 的 BPM** | 变速段里 duration 会错 |
| 偏移 | `TimeFromBPMListAndBeat` 里 `arg2 += (timing+visual+gimmick)*song_speed/1000` | 少一个 offset 就整体提前/延后 |
| 多 mod 重叠 | 同一变量被多个 tween 写 → **后启动的覆盖前者**（单变量，无叠加） | 若我们做"累加式"实现会完全不同 |
| 目标 | `proxy >= 0` 时不写 `cc` | 把 proxy 当 note mod 会让 note 乱飞 |
| 回调 mod | `freeze`/`jumpto_*`/`playspeed` 走 callback 分支 | 当普通数值 tween 会毁掉时间轴 |

### 3.1 `jumpto_beat` 调试跳转

原版回调只使用 `value2`：

```text
<触发 beat>,0,linear,_,<目标 beat>,jumpto_beat,-1
```

`value1` 被忽略；目标 beat 通过当前 BPM 表换算为谱面毫秒并直接 seek 音频。当前播放器在
时钟跨越回调起点时执行一次跳转，同时重锚 `AudioSettings.dspTime` 时钟、清空后处理历史和
瞬时粒子，并把判定游标移到目标位置。被跳过的 note 不会被补算成 MISS，方便专门调试 gmk。

`ENABLE_MUSIC_CONTROL:false` 会让回调不生效，与原版配置一致。向前和向后跳都支持；同一帧跨过
多个 jump 时按源顺序采用最后一个。

### 3.2 侧边冲击波与拖尾

以下回调共用一套确定性侧边渲染：

```text
sides
unraveling_sidething
astellion_sidething
apocalypse_sidething
apocalpyse_sidething   # 兼容语料中的历史拼写，原版该拼写会被静默跳过
lr_sides_blue / lr_sides_red
lr_sides_rev_blue / lr_sides_rev_red
```

Unravel / Apocalypse 从中央向两侧展开并生成粒子拖尾；Astellion 使用独立侧条并在屏幕随机位置生成
两个扩散光环；Lorelei 使用蓝/红两帧侧条。侧条在 depth 260，拖尾在其后一层，Astellion 光环在
depth 259。随机位置、色相、碎片大小和旋转均由事件序号与发射序号确定，暂停、seek 和重放结果一致。

### 3.3 `recolor` / `fx_red`

`recolor` 是回调型 gimmick：每次触发随机一个 `0..255` 的 HSV 色相。实现中色相由该回调的
源事件序号导出，因此 seek、重放和暂停恢复不会换色。`fx_red` 非零时启用同一个 colourise 滤镜，
`fx_red_intensity` 控制从原画面到双色调映射的混合强度。

colourise 按亮度映射：低亮部分从黑渐变到当前色相，高亮部分从当前色相渐变到白。该效果在
其他自定义滤镜之前执行，随后才应用 `fx_glow`，与原版 `FX_red @ -2300`、`FX_glow @ -1700`
的上下顺序一致。

---

### 3.4 `fx_underwater`

`obj_custom_gimmick` 默认强度为 `0.01`，值不限制在 0～1；`0` 为恒等。
按原版 `_filter_underwater_shader` 和导出的 256×256 噪声纹理采样，强度单位保持
320×180 原版 application surface 的像素尺度，RGB 偏移倍率分别为 2、1.5、1。
两组采样尺度为 `(20,2)`、`(100,10)`。Custom Songs Mod 3.4.1 的
`codepatches/FXLayerFix/fx_layer_add.gml` 将速度设置为 `0.01`、`0.03`，覆盖
内建定义及 angelstar 房间的第二组 `0.025`；两项均按效果定义的
`convertValueToTimeModulated=1.0` 乘秒数。游戏使用白 tint、黑 glint/add，
因此不会添加内建效果默认的蓝色染色。

独立房间 pass 按 `FX_underwater @ -1400 → FX_chroma @ -1500 → FX_film @ -1600 → GUI proxy 裁切/变换`
执行，再走现有颜色和主 shader、调校后的 glow；无 proxy 时同样作用于全画面。
与 film 一样，时间使用当前谱面秒数，暂停与 seek 可重复。原版运行器滤镜时钟的
启动相位未做逐帧实机同步对照。

### 3.5 `fx_chroma_distort`

原版 `mod_setup` 注册的全局 mod，`cc_Step_1` 只将值写入 `FX_chroma` 的
`g_Distort2Amount`；Custom Gimmicks 文档未重复列出，语义见 Custom Songs Mod 3.4.1
`文档/vsm格式说明.md`。该模组将默认值由 `0` 修正为 `0.01`，并启用此层。
按原版 shader 和 `scene_gameplay` 房间参数还原：第一组 amount 固定为 0，
第二组 scale 为 `(60,35)`、速度 `0.046`（按秒调制），chroma spread 为 3，
RGB 偏移倍率为 4、2.5、1。使用 underwater 的原始噪声纹理，保持 320×180 像素尺度。

此效果独立于自定义主 shader，也支持 base/ram 的同一全局 mod；无 proxy 时仍执行。
`0` 按原版文档表现为黑屏（保留源 alpha），不表示关闭；用 `0.01` 回到默认的微弱扭曲。
实现将零值的 NaN 黑屏结果显式化，避免不同 GPU 对除零结果的处理差异。
强度不钳制到 0～1，当前语料 18 个文件、62 条指令，参数覆盖 0～200。
时间同 underwater/film 使用谱面秒数，原版滤镜时钟相位仍未做同步逐帧对照。

## 4. 滚动公式：两套实现与它们的差异

### 4.1 标准版（`NoteMods.gml:42-54`）

```
y = 144
  - (((distance - yoffset) * 0.1 + driven * bps * 22) * scrollspeed * scrollind[lane] * velocity)
  - wave * 0.2 * sin(distance * 0.006578947368421052)
  + boost(distance)
```

### 4.2 Custom Gimmicks 版（`csmNoteMods.gml:38-65`）

```
curms      = (freeze == 0) ? currentms : freeze
excatCurMs = warpedTime(curms + yoffset + yoffsetind[lane])
excatDist  = (distance + curms) - excatCurMs
y = 144 - (excatDist / 10) * scrollspeed_default * velocity * scrollind[lane]
  - driven * bps * scrollspeed * velocity * 22 * scrollind[lane]
  - (wave / 100) * 20 * sin(distance / 152)
  + boost(...)
```

换算后两者**在无 SV 时等价**（`(wave/100)*20 == wave*0.2`，`1/152 == 0.0065789`）。
差别只有一处，但很关键：

- 标准版 `distance` **就是** 时间差；
- csm 版 `distance` 被 `warpedTime` 变换过 —— 也就是 **SV 的实现方式**。

### 4.3 SV 的真实做法（`o_scrollSpeedHandler_Create_0:95-142`）

```
disPrefix[i] = disPrefix[i-1] + (t[i]-t[i-1]) * velocity[i-1]     # 速度的积分
warpedTime(t) = disPrefix[idx] + (t - t[idx]) * velocity[idx]     # 分段线性
_svCachedDist = warpedTime(note.ms)                               # 每张谱缓存一次
```

于是 note 的"视觉距离" = `warpedTime(note) - warpedTime(now)`。
**这就是我们要实现的核心**：把距离定义成"被速度积分变换后的时间差"，而不是裸 ms。

### 4.4 KG 的实现差在哪

| 项 | 原版 | KG | 影响 |
|---|---|---|---|
| wave 相位 | `sin(distance/152)` | `sin(distance*0.0065789)` | 等价 ✅ |
| SV | `warpedTime` 积分 | 无 | **有 velocity 的 33 张谱会全错** |
| driven | 乘 `scrollind` | 乘 `laneScroll` | 等价 ✅ |
| boost | `bd*((bt-d)/bt)^3 - bd` | 同 | 等价 ✅ |
| 默认 boost_time | **300**（`cc_Create:147`） | 参数默认 0 | 边界情况不同 |

结论：KG 的公式可以照抄，但 **SV 必须我们自己补**，否则 33 张谱不可用。

---

## 5. mod 全表（只列影响 note 渲染的）

| mod | 权重 | 默认 | 作用 | 谱数 |
|---|---|---|---|---|
| `scrollspeed` | 0 | 1.2（= speed/5+1） | 全局滚动倍率 | 4 |
| `velocity` | 2 | 1 | 与 scrollspeed 相乘；**SV 主入口** | 33 |
| `scrollind0..6` | 1.5 | 1 | 单轨滚动倍率 | 7 |
| `yoffset` | 1.5 | 0 | 时间平移（等效整体滚动位移） | 25 |
| `yoffsetind0..6` | 1.5 | 0 | 单轨 | 5 |
| `xoffset` | 1.5 | 0 | 轨道横向位移 | 16 |
| `xoffsetind0..6` | 1.5 | 0 | 单轨横向 | 15 |
| `xoffsetb` / `xoffsetindb0..6` | 1.5 | 0 | 额外的全局 / 单轨横向像素偏移 | — |
| `yoffsetb` / `yoffsetindb0..6` | 1.5 | 0 | 额外的全局 / 单轨滚动时间偏移（毫秒） | — |
| `wave` | 2.5 | 0 | 正弦抖动（幅度 = wave*0.2，周期 152ms） | 17 |
| `driven` | 4 | 0 | 偏移随 BPM 累计 | 1 |
| `boost_time` / `boost_distance` | 2.5 | 300 / 0 | 变速式位移（三次缓动） | 4 |
| `beat` | 1.5 | 0 | 按拍律动的横向摆动（周期 2 拍） | 23 |
| `noterot` | 2.5 | 0 | note 旋转角（同时翻转 x/y offset 符号） | 24 |
| `notealp` | 1.5 | 1 | 全局透明度 | 22 |
| `notealpind0..6` | 1.5 | 1 | 单轨透明度 | 1 |
| `freeze` | 2 | 0 | 冻结当前时间（`curms` 固定，beat 继续走） | 9 |
| `drawuntil` / `drawdist` | 0 | ∞ | 渲染剔除距离 | 0 |
| `hom` | 2 | 0 | 判定区/overlay 淡出（非 note） | 2 |

---

## 6. 我们的差距（逐条，可勾选）

| # | 差距 | 现状 | 影响 |
|---|---|---|---|
| 1 | `.vsm` 解析 | 无 | 71 张谱的演出全部缺失 |
| 2 | BPM 表（beat↔ms） | `VscChart` 只存事件，没建表 | 无法把 beat 换算成 ms |
| 3 | offset 三件套 | 无（只有"从头开始播放"） | 与音频/视觉对不齐 |
| 4 | mod 时间线 + tween | 无 | 所有 mod 恒为默认值 |
| 5 | SV（velocity 积分） | 无 | 33 张谱滚动全错 |
| 6 | 每轨 scrollind / yoffsetind / xoffsetind / notealpind | 无 | 7/5/15/1 张谱缺效果 |
| 7 | xoffset / beat / noterot / notealp | 无 | 16/23/24/22 张谱缺效果 |
| 8 | freeze | 无 | 9 张谱的时间轴会跑飞 |
| 9 | boost / driven / wave | 字段有、恒 0 | 4/1/17 张谱缺效果 |
| 10 | 未知 mod 容错 | — | 遇到 `uhnoise`/`fish` 等自定义 mod 必须忽略而不是崩 |

---

## 7. 陷阱清单（实现时的"坑"，按踩到的概率排序）

1. **beat vs ms**：`.vsm` 全部用 beat；换算必须走 BPM 表，不能 `beat * 60000/bpm`（BPM 会变）。
2. **初始 BPM 是 `bpm_display * 2`**（`LoadSong.gml:23`）：第一条 BPM 事件之前的区间用它。
3. **`duration` 用起始 BPM**，不是结束处的 BPM。
4. **`_` 哨兵 = 573613**：不是 0，也不是"跳过"；是"保持当前值"。
5. **区间展开的浮点误差**：`0.1` 步长会产生 `70.99999`；边界判断要留 epsilon。
6. **mod 必须按 beat 稳定排序**，且推进是单调指针。
7. **同一 mod 重叠 = 后者覆盖**，不做叠加。
8. **per-lane 索引 0..6**：0-3 键轨、4-6 bumper；`scrollind4..6` 是 bumper 轨的。
9. **wave 用距离、指数 1/152**；写成 `sin(time/152)` 会随 playhead 抖动。
10. **driven 依赖 `bps`（当前 BPM/60）**，BPM 变化会改变**已有音符**的位置，不能缓存。
11. **boost 门控**：`boost_distance != 0` 才生效；`boost_time` 默认 300，不是 0。
12. **freeze**：`curms` 固定但 beat 继续走 → 判定继续、视觉冻结；渲染要用冻结时间。
13. **三个 offset** × song_speed 才进 `TimeFromBPMListAndBeat`。
14. **proxy >= 0 不写 cc**：那是图像/精灵的 mod，不要套到 note 上。
15. **自定义 mod**（`uhnoise`/`fish`/`angelstar_checker_set`…）来自 gimmick 对象，未实现就忽略。
16. **`!obj` 决定对象**：`obj_custom_gimmick` 有额外 mod 表；`obj_ram_gimmick` 还有自己的绘制。
17. **`.vsm` 编码**：UTF-8、可能有 BOM/CRLF/中文头（`!0:闂…`），读取要容错。
18. **时间源唯一**：`currentms` 与 `currentbeataccurate` 必须互为反函数，不能各自累加。
19. **`noterot` 的 x/y offset 符号翻转**（`obj_note_rendering_Draw_0:11-12`）。
20. **`notealp` 与 `notealpind` 相乘**，不是相加。

---

## 8. 实施计划（G0 → G5）

### G0 语料探针与数据模型（半天）
- 用 Python 扫全部 `.vsm`：字段完整性、未知 mod、beat 区间、`_` 使用率、ease 分布
- 产出 `out/vsm_stats.json` + 兼容性报告
- **验收**：71 个文件 100% 可解析；未知 mod 有清单；不崩溃

### G1 BPM 表与 beat↔ms（1 天）
- `Chart/BpmTimeline.cs`：`(start_time, start_beat, bpm)` 列表，二进制查找
- `TimeFromBeat(beat, chartOffset)`、`BeatFromTime(ms)`、`BpmAtBeat`
- **验收**：随机 1000 个 beat 往返误差 < 1e-6；与 Python 实现逐点一致

### G2 `.vsm` 解析器（1 天）
- `Gimmick/VsmParser.cs`：头、mod 行、beat 区间展开、`_`、未知 mod 容错
- 输出 `List<ModEvent>{ beat, dur, ease, from, to, mod, proxy, isCallback }`
- **验收**：71 个文件解析行数与 Python 一致；未知 mod 只告警不抛

### G3 mod 运行时（1.5 天）
- `Gimmick/ModState.cs`：`scrollspeed/velocity/scrollind[]/yoffset(+ind)/xoffset(+ind)/wave/driven/boost_*/beat/noterot/notealp(+ind)/freeze`
- 按 beat 推进的 tween 队列（每帧求值，last-write-wins）
- `Snapshots(nowMs)` 供渲染读取，判定侧不受影响
- **验收**：单测覆盖"重叠覆盖"、"边界 `>=`"、"duration 用起始 BPM"

### G4 渲染接入（2 天）
- 第一步（视觉收益最大）：`scrollspeed + velocity + scrollind` → **SV 积分距离**
- 第二步：`yoffset(+ind)`、`wave`、`driven`、`boost`
- 第三步：`xoffset(+ind)`、`beat`、`noterot`、`notealp(+ind)`、`freeze`
- **验收**：有 SV 的谱在变速点前后 note 间距连续、不跳；与 KG 同帧对比 y 误差 < 1 单位

### G5 校验与回归（1 天）
- Python oracle 与 Unity 输出 CSV 对比（每 50ms 采样 scroll/y/offset）
- 回归：137/137 解析、自动播放 1,010,000 不变
- **验收**：3 张有代表性的谱（纯 velocity / 有 xoffset+beat / 有 freeze）逐帧对拍

---

## 9. 验证方法

1. **Python oracle**：同一套公式独立实现，导出 `(ms, scroll, yoff, wave, noteY[7])`，
   与 Unity 导出的同结构 CSV 做数值 diff（阈值 1e-3）。
2. **谱面不变量**：任意 note 在其判定时刻 `y == 144`；SV 不应改变 note 的**到达时间**，只改变间距。
4. **语料不变量**：71 个 `.vsm` 全部解析成功；`_` 占 17.7%（8,304/46,856），`proxy=-1` 占 75.6%。

---

## 10. 范围与风险

| 项 | 决定 | 理由 |
|---|---|---|
| proxy 图形/精灵 mod（`prx`/`przmc`/`fx_glow`…） | **不做** | 占指令数大头，但不影响 note 判定与滚动；做了也只能在 320×180 里近似 |
| `mpf` 逐帧脚本 | 不做 | 全库 4 处，且依赖对象内部函数 |
| `jumpto_beat` | 做 | 调试 gmk 的音频/时间轴跳转；`jumpto_s`/`playspeed` 仍待做 |
| `jumpto_s` / `playspeed`（秒跳转/音频变速） | 不做 | 需要完整播放路线和变速率音频 |
| `sides` / `*_sidething` / `lr_sides_*` | 做 | 侧条、拖尾、Astellion 光环与 Lorelei 蓝/红侧条 |
| `recolor` / `fx_red` / `fx_red_intensity` | 做 | 确定性 HSV 换色与 colourise 双色调滤镜 |
| 自定义 mod（`uhnoise`/`fish` …） | 忽略 + 告警 | 属于歌曲专用 gimmick 对象 |
| `freeze` | 做 | 9 张谱，且会毁时间轴 |
| `noterot` | 做 | 24 张谱，纯渲染 |

**最大风险**：SV 与 tween 求值的**时间尺度不一致**（一个用 warped time、一个用 beat time）。
G3 里必须先定死"渲染读哪个时钟"，否则后面每加一个 mod 都要返工。

---


---

## 11. 附录：proxy 到底是什么（代码验证后的修正版）

> **修正**：我最初的判断是"proxy = 一张被演出的图片"。**这是错的**。
> 读完 `obj_base_gimmick_Draw_64` 后确认：**proxy 是"把已经渲染好的画面裁一块、变形后重新贴回去"的屏幕空间切片**。

### 11.1 绘制流程（`obj_base_gimmick_Draw_64:9-192`）

```
1)  surface_target(aft); draw_surface_ext(application_surface, ...)   // 把当前整帧拷进 aft
2)  surface_untarget();
    // 把轨道区以外的画面原样贴回（x<81、x>239、y165..180），并盖住底部 UI 条
3)  for (i = proxyCount-1; i >= 0; i--)        // 倒序：proxy 0 最后画 = 最上层
      with (proxies[i]) {
          left  = 113 - shxa;  right = left + 95 + 2*shxa;   // 默认裁"轨道那条"
          top = 0; bottom = 165;                             // 可被 prct/prcb/prcl/prcr 改
          _x = 160 + prx+prxb+prxc+prxd;
          _y = 82  + pry+pryb+pryc+pryd;
          _xsc = przm*przmb*przmc*przx*cos(prrx);
          _ysc = przm*przmb*przmc*przy*cos(prry);
          _ang = prrz + prrzb;
          M = 平移 × 缩放 × 旋转 × 斜切(prsx)
          shader_set(shader_00_sine);  // 正弦波 + 8 个裁剪参数
          draw_surface_general(aft, left, top, w, h, ...)     // 把这块画面按 M 再画一次
      }
```

也就是说：**proxy 画的不是美术资源，而是"刚才那一帧"本身**。
`!proxies:13` = 同一帧画面被复制 13 份、各自裁切+变形+叠加。

### 11.2 玩家实际看到的（对应字段）

| 观感 | 驱动字段 | 说明 |
|---|---|---|
| 整条轨道左右滑走 / 上下滑落 | `prx`(+`prxb/prxc/prxd`)、`pry`(+...) | 4 路相加，可叠多层位移 |
| 轨道被拉宽/压扁/呼吸 | `przm`、`przmb`、`przmc`、`przx`、`przy` | 相乘，`przm` 是主缩放 |
| 轨道倾斜/旋转 | `prrz`（+`prrzb`） | 角度制，正负决定方向 |
| 轨道变平行四边形 | `prsx`（+`prsy` 仅 custom gimmick） | 斜切 |
| 轨道像水波/果冻抖动 | `shxa`、`shya`（振幅）、`shxp`、`shyp`（周期） | 正弦着色器，独立于矩阵 |
| 画面被切成上下/左右两段错位 | `prct`、`prcb`、`prcl`、`prcr` | 裁切比例，默认 0.08/0/0.35/0.35 |
| 切片淡入淡出 | `pra` | 0..1 |
| 画面顶部/底部被"吃掉"一块 | `shct`、`shft`、`shcb`、`shfb`、`shcl`、`shfl`、`shcr`、`shfr` | 8 个裁剪/描边参数 |
| 梯形透视（仅 custom gimmick） | `prtrX`、`prtrY`、`prtrD` | 默认沿用 `MatrixTrapezoidal`。配置开启 `NEW_PRTRX_CALCULATION` 后，X/Y 为角度，D 为逐 proxy 物距（默认 320） |

**关键 gameplay 事实**：变形发生在"渲染之后"，所以 **note 的真实位置、判定、输入完全不受影响**。
玩家看到轨道在扭，但打点仍然在原来的坐标上——这就是它"既炫又难"的原因。

### 11.3 真实语料片段（`ayowtf/Encore.vsm`）

```
123.9375,1,outSine,0,0,pra,0        # proxy 0：淡出
-17.9375,1,linear,_,320,prcl,0      # proxy 0：左裁切 0 → 320（整条切走）
0,0,linear,1,1,pra,1                # proxy 1：先设为不透明
124.0625,1.875,outCubic,0,-45.4,prx,1   # proxy 1：1.875 拍内向左平移 45.4px
```

效果：一条轨道切片在 1.9 拍里向左滑出 45px 并淡掉，同时另一条按裁切"擦除"。
这属于典型的"段落转场"，而不是单个 note 的动画。

### 11.4 对我们的架构含义（比"留个接口"更硬的要求）

1. **必须有"渲染到 RenderTexture"这一步**：proxy 只能对已渲染的帧做操作。
   现在我们是直接画到屏幕，将来要插捕获，所以**别把游玩画面画进 OnGUI**（现在 HUD 在 OnGUI，正确）。
2. **每个 proxy = 一个 quad + 一张 RT + 一个材质**（矩阵 + 正弦/裁剪 shader），按 proxy 序号倒序叠加。
3. **裁剪区域**是屏幕像素坐标（320×180 空间），不是世界坐标 —— 说明这层必须放在"接近屏幕空间"的 pass。
4. 因此渲染分层要提前规划：
   `playfield → RT → (proxy 合成) → 输出`，HUD 永远在最上层且不进 RT。

### 11.5 黑色覆盖层：为什么轨道底下会黑（已确认）

`obj_base_gimmick_Draw_64` 是 **Draw GUI** 事件（事件号 64），它在整帧画完之后运行：

（原版行为说明，不附代码）

结论：

- **整个 GUI 层先被清成不透明黑**，所以玩家看到的"底"是黑的；
- 只有**左右两侧（0..81、239..320）和底部（165..180）**从拷贝里贴回来；
- **中间 x 81..239、y 0..165 的区域保持黑**，只能靠 proxy 的裁切切片去覆盖 —— 这就是"轨道底下糊了一层黑"的来源；
- proxy 默认裁 **x 113..208、y 0..165**（`left = 113 - shxa`，`right = left + 95 + 2*shxa`），正好盖住 4 条轨（114.5..206.5），所以恒等变换时看不出黑边，一旦切片位移/缩小/半透明就会露出黑；
- 底部 UI 条 165..180 额外被黑色盖一层，透明度由 `mod_uialpha` 控制（`proxyMode00` 为 true 时不盖）；
- 整层的总透明度是 `1 - mod_hom`（第 21、26 行）——`hom=1` 时整屏变黑。

**为什么要黑**：proxy 是"裁一块画面变形后重画"，如果不先把原画面清掉，就会同时看到未变形的原图和变形副本（重影）。黑色是刻意的"抠图底"。

### 11.6 正弦着色器（已从 `原版游戏数据` 导出源码）


```glsl
float alp =
    clamp((uv.y - ct) * (1.0/max(ft,0.0001)), 0, 1) *      // 上边：ct 以上透明，ft 为羽化宽度
    clamp(((1.0 - cb) - uv.y) * (1.0/max(fb,0.0001)), 0, 1) *   // 下边：1-cb 以下透明
    clamp((uv.x - cl) * (1.0/max(fl,0.0001)), 0, 1) *      // 左边：cl 以左透明
    clamp(((1.0 - cr) - uv.x) * (1.0/max(fr,0.0001)), 0, 1);    // 右边：1-cr 以右透明

float xWave = sin(Time*xspd*π + 180.0*π*uv.y*(1.0/xperiod)) * (xamp*Texel.x);
float yWave = cos(Time*yspd*π + 180.0*π*uv.x*(1.0/yperiod)) * (yamp*Texel.y);

vec4 col = v_vColour * texture2D(gm_BaseTexture, uv + vec2(xWave, yWave));
col.a *= alp;
```

对应的 proxy 字段 → uniform：

| uniform | proxy 字段 | 语义 | 单位 |
|---|---|---|---|
| `ct` / `ft` | `shct` / `shft` | 上裁切点 / 羽化 | UV 0..1 |
| `cb` / `fb` | `shcb` / `shfb` | 下裁切点（1-cb） | UV 0..1 |
| `cl` / `fl` | `shcl` / `shfl` | 左裁切点 / 羽化 | UV 0..1 |
| `cr` / `fr` | `shcr` / `shfr` | 右裁切点（1-cr） | UV 0..1 |
| `xspd` / `xperiod` / `xamp` | `shxs` / `shxp` / `shxa` | 横向波动：速度 / 周期 / 幅度 | 幅度是**像素**（乘 Texel） |
| `yspd` / `yperiod` / `yamp` | `shys` / `shyp` / `shya` | 纵向波动 | 同上 |
| `Time` | — | 取 **`cc.currentbeataccurate`（拍数）**，不是秒 | 拍 |
| `Texel` | — | 被采样表面的 texel 尺寸（320×180 → 1/320、1/180） | — |

关键点：**波动速度的单位是"拍"**，所以变速/停拍时波纹会跟着停；幅度是像素，且裁切区域会按 `shxa` 自动加宽，避免采样到外面。

Unity 移植现已通过 `Assets/Shaders/ProxyMask.shader` 实现四个 clip、四个 feather，
以及 `shxs/shxp/shxa`、`shys/shyp/shya` 两组 sine 位移。采样传入完整 320×180 画面 UV，
并在 shader 内把 Unity 的 Y-up UV 转回原版 Y-down；时间使用当前拍数，
`Texel` 使用 320×180 逻辑尺寸。

### 11.7 `prvib`（已确认）

`obj_ram_gimmick` 的逐帧 `quake(beat)`：

（原版行为说明，不附代码）

即 **震动幅度 = `prvib` 像素，作用在 `prxd`（x 偏移第 4 路），每 1/32 拍重随机一次**，
用拍数做种子所以每次播放一致（不是真随机）。

### 11.8 `proxyMode00`（已确认）

`obj_00_gimmick` 与 `obj_tutorial_gimmick` 在 Create 里置 `proxyMode00 = true`，其余（含 `obj_base_gimmick`）为 false。
差异：

1. **不再盖底部 UI 黑条**（`if (!proxyMode00)` 才盖）——「00」类演出保留自己的 UI；
2. proxy 绘制走另一条分支：直接用 `surf_x/surf_y` + 斜切矩阵绘制，**不乘 `MToOrigin/MFromOrigin` 的梯形栈**；
3. 其余（裁切区域、正弦着色器、alpha）完全一致。

### 11.9 剩余未验证

- `prsx/prsy` 斜切角度的符号/素材组合仍需更多 representative 截图
- `event_user(10)` 里还画了什么（base gimmick 末尾调用）
- `obj_custom_gimmick_Draw_74` 相对 base 的额外绘制（Draw GUI Begin 层）
### 11.10 `prcl` / `prcr`（已确认）

三份绘制代码（`obj_base_gimmick_Draw_64:117-127`、`obj_base_gimmick_Other_21:117-122`、`obj_custom_gimmick_Draw_74:98-103`）**完全一致**：

（原版行为说明，不附代码）

**语义**：`prcl` / `prcr` = 被裁切画面的**左/右边界，单位是 320×180 画布上的像素**（不是 0..1）。
默认边界是 `[113 - shxa, 208 + shxa]`，正好盖住 4 条轨（114.5..206.5）。

**证据 1（作者自己的注释）**：`guaiwenshu/Encore.vsm:21` 有一条 `!0:` 注释，原文是

```
!0:按需调整 prcl 和 prcr，这两个分别指代表截取范围的左右像素
```

**证据 2（转换器）**：`obj_gimmick_converter2_Other_10:180-181`

（原版行为说明，不附代码）

即"宽度 24px 的窗口随 segmentl 平移"，把左右当成**两条边**而不是两个比例。

**证据 3（语料统计，122 组 proxy 配置）**

| 写法 | 数量 |
|---|---|
| 只设 `prcl` | **98** |
| 两个都设 | 24 |
| 只设 `prcr` | 0 |

`prcl` 取值 0..1000、`prcr` 取值 108..320；典型成对写法是 `(114,138)`、`(137,161)`、`(183,207)` 这种 24px 窗口。
`prct`/`prcb` 则只有 0 / 0.5 —— 印证"上下是比例、左右是像素"这个不对称。

**坑（必须注意）**：代码里没有 `else` 补默认值 —— **只要设了任一边，两边都会被直接采用**。
所以"只设 prcl"时 `right` 仍是哨兵 0.35，`_wreal = 0.35 - prcl` 变成**负数**；
GM 会把负宽矩形按其两个端点展开。实际画面上仍是正常轨道方向，不能把“宽度为负”
再次解释成水平翻转：`cutie_ftv/Finale` 在 32 个 proxy 只设置 `prcl=320` 时，
预期仍是左蓝右紫，而不是交换两侧。渲染时应保留 signed 数据，但把目标区域按端点顺序
归一化为正宽，并正向采样 `min(left,right)..max(left,right)`。

**通用观察**：`prcl=320` 在 `cutie_ftv/Finale.vsm` 里被用来一次性"隐藏全部 32 个 proxy"（beat -100、时长 0），
无论 A 还是 B 都得到"不可见"，所以这类用法没有歧义；有歧义的只有"动画到中间值"那 98 组里的少数。

### 11.11 `prcl` / `prcr`：proxy 带走画面的哪一块（含 UI 与否）

**用途（用户实测 + 代码一致）**：`prcl`/`prcr` 定义 proxy **从当前帧里裁走哪一条横向范围**。
默认窗口是"轨道条"，所以 proxy 移动时 **UI 留在原地**；把它们设成 320 这种"屏幕外"的值，
窗口就扩到整屏，**UI 也被切进切片、跟着 proxy 一起动**。

代码（三份绘制代码一致）：

（原版行为说明，不附代码）

关键点（也是"只设 prcl"那 98 组能工作的原因）：

1. 哨兵是 `0.35`，代码**没有给另一边补默认值** —— 只设 `prcl` 时 `right` 就是 `0.35`；
2. `right < left` 时宽度为负。最终覆盖范围是 `[right, left]`，但轨道画面方向仍保持正常；
   `prcl = 320` 单设时，窗口展开为约 `[0.35, 320]` 的整屏切片，不能额外镜像轨道；
3. 这正好解释 `cutie_ftv/Finale.vsm:183` 在 beat -100 给 32 个 proxy 一次性设 `prcl = 320`：
   让它们开场就"携带整屏（含 UI）"，后面的位移/旋转连 UI 一起带走。

**可实现规则（建议）**：

```csharp
float left  = 113 - shxa, right = 208 + shxa;
if (prcl != 0.35f || prcr != 0.35f) { left = prcl; right = prcr; }
float signedWidth = right - left;                    // 必须保留符号
float sourceLeft = min(left, right);
float destinationAnchor = left - (113 - shxa);
float destinationLeft = min(destinationAnchor, destinationAnchor + signedWidth);
// 目标矩形使用 abs(width)，源画面仍按 min(left,right)..max(left,right) 正向采样。
```

**当前 Unity 映射**：proxy 活跃时 HUD chrome 已渲染进 gameplay capture，
因此使用全宽 `prcl/prcr` 时会和轨道一起被切片。Combo 与判定字属于 Draw GUI，
仍在最终后处理之后固定绘制。

### 11.12 透明 proxy 背景模式（后续实现约束）

原版 proxy 先把轨道中央清成不透明黑，再重画变形的 proxy 切片。黑底用于隐藏未变形的原画面，
避免 proxy 平移、缩小或半透明时出现重影。后续 Unity 版计划提供选项
**“保留原版黑底 / 透明 proxy 背景”**，默认仍以原版行为为准。

**Emitted rule**：非原版模式必须由谱面 gimmick 显式启用，使用全局 VSM mod：

```text
proxyblackbg = 0   // 使用独立 background-only RT，不绘制黑底
proxyblackbg = 1   // 原版黑底（默认）
```

透明模式的目标不是“保留原轨道作为底图”，而是：

```text
正常背景色或背景图
→ 背景粒子
→ 可被 proxy 捕获的轨道与移动 UI
→ 捕获为 RGBA RenderTexture
→ 从原合成目标清除这些轨道/UI（alpha = 0）
→ 按 prcl/prcr/prct/prcb 裁切并绘制 proxy
→ 固定 Combo、判定字等 GUI
```

因此：

- 捕获帧只作为 proxy 采样源，完成后不能继续作为原图显示，否则会留下未变形的重影。
- 清除颜色必须是透明，不能是不透明黑；如果底层背景本身是黑色，视觉上仍会看到黑色，因此需允许透明、纯色或背景图。
- RenderTexture 必须保留正确 alpha；清屏、采样、代理变换和最终合成都应使用预乘 alpha 的一致规则，避免黑边。
- 固定 GUI 在 proxy 合成后绘制，不进入捕获，也不跟随 proxy。

`prcl/prcr` 决定哪些 UI/粒子进入 proxy：

| 裁切范围 | 背景粒子 | 左右/底部 UI | 轨道与 note |
|---|---|---|---|
| 默认 `113..208`（含 `shxa` 扩展） | 裁切外保持正常；范围内被复制进 proxy | 留在原位 | 进入 proxy |
| 约 `0..320` 全宽 | 全屏捕获区域内的粒子随 proxy 移动 | 进入 proxy 并随其移动 | 进入 proxy |

全屏裁切常见写法是：

```text
prcl = 0
prcr = 320
```

或者：

```text
prcl = 320
prcr 保持哨兵 0.35
```

后者经负宽端点归一化得到约 `[0.35, 320]`。不能写成 `prcl=320, prcr=320`，
因为两边相等时宽度为零，proxy 没有内容。

注意：`prcl/prcr` 只能控制“捕获帧里是否包含 UI”，不能自动决定 UI 层级。
当前 Unity 版已将侧边信息、底部栏和 HUD chrome 归入“可移动捕获层”，
把 Combo、判定字等归入“固定 GUI 层”。

### 11.13 `prz`：proxy 的深度轴（IC 扩展）

原版的 proxy 全部落在同一张合成平面上，因此只有 2D 变换。`prz` 给单个 proxy 一个
**离合成平面的深度**（320×180 像素单位），合成阶段据此做透视缩放：

```text
scale = D / (D + prz)        // D = 720，也就是合成平面到视点的逻辑距离
```

- `prz = 0` 是恒等（`scale = 1`、绘制顺序与参考一致），所以没写 `prz` 的谱面渲染完全不变。
- 正值把切片推远（变小），负值拉近（变大）；范围夹在 `[-180, +360]`，即 `scale ∈ [4/3, 2/3]`。
- 缩放中心是合成画布中心 `(160, 90)`，因此切片会同时朝中心收拢——这是透视而不是单纯缩放。
- 多片重叠时按 `prz` **从远到近**绘制，近片盖住远片；`prz` 相同的片保持参考顺序（proxy 0 最后画、在最上层）。
- 名字避开了 `przm/przmb/przmc/przx/przy` 这些缩放字段；它不参与 `prcl/prcr` 的裁切语义。
- 与摄像机的 3D 方案互补：世界在 capture 里由摄像机倾斜，切片之间的层次由 `prz` 决定；两者互不覆盖。

### 11.14 `cam*`：游玩层的 3D 摄像机（IC 扩展）

把「游玩层」整体放进一个 3D 容器，由一台透视摄像机拍摄。轨道：

| 轨道 | 含义 | 默认 / 范围 |
|---|---|---|
| `cam3d` | 开关，非 0 才启用（且要求本帧走 proxy 合成） | 0 |
| `camx` / `camy` | 世界平移（320×180 像素；`camy` 正 = 向下，GM 习惯） | 0，±2000 |
| `camz` | 世界深度，正 = 远离镜头（变小） | 0，[-300, 900] |
| `camrotx` / `camroty` | 俯仰 / 偏航（度）：正 X = 顶部后仰，正 Y = 右侧后仰 | 0，±75 |
| `camrotz` | 滚转（度，正 = 顺时针） | 0，回绕到 ±180 |
| `camzoom` | 均匀缩放 | 1，[0.25, 4] |
| `campivotx` / `campivoty` | 旋转/缩放中心（playfield 坐标，y 向上） | 160 / 90，±400 |

要点：

- **静止即原版**：摄像机在离 `z=0` 平面 720 px 处，竖直 FOV = `2·atan(90/720) ≈ 14.25°`，
  所以 `z=0` 上仍是 320×180 的 1:1；不写这些轨道（或写全 0）时渲染与之前逐像素一致。
- **只在 proxy 合成时启用**：`cam3d` 与「本帧 proxy 激活」同时成立才会把摄像机切成透视；否则保持正交。
- **容器范围**：playfield（notes / 轨道 / 判定线 / hold overlay）、判定框、按键光柱、命中粒子会跟着动；
  HUD、固定 combo dust（IMGUI 绘制）、斜切层、背景粒子/VSP 图片/DF 网格等留在容器外，保持平直。
- **剔除放宽**：`camzoom < 1` 或倾斜时视口比平放更大，`Game` 会把 playfield 的剔除阈值乘以
  `1/(zoom·cos rotx·cos roty)`（上限 4 倍），避免边缘音符被提前裁掉。
- **与 `prz` 分工**：摄像机负责「capture 里的世界透视」，`prz` 负责「切片之间的层次」；两者互不覆盖。
- **与 `fieldrot` 分工**：`fieldrot` 是逐音符绕判定线中点的 2D 旋转，容器变换在它之后整体作用。
- 判定完全不受影响（时间驱动），`autoplay` 的分数/物数不变。

## 12. 两代图片系统（影响 gmk 实现顺序）

原版/社区其实有**两套互相独立的图片演出系统**，我们的规划必须分开对待：

| | legacy proxy（`pr*`） | CGMK 1.14.2（`img*`） |
|---|---|---|
| 数据源 | `.vsm` 的 mod 行，目标 `proxy >= 0` | 谱面目录的 **`.vsp`**（声明图像）+ `.vsm` 的 `img*_[图像名]` |
| 绘制对象 | **已渲染帧的裁切副本**（framebuffer 切片） | **独立图片**（PNG / 动态条带） |
| 变换字段 | `prx/pry/przm/prrz/prsx/pra` + `sh*` 着色器 | `imgx/imgy/imgrot/imgscalex/imgscaley/imgskewx/imgcolrgb/imgalp/imgidx` |
| UI 问题 | 有（会拖走 HUD）→ 需要 `prcl/prcr` 遮盖 | 没有（不复制帧） |
| Unity 实现 | 需要 RenderTexture 捕获 + quad 合成 | 直接 sprite + transform，**简单得多** |
| 语料用量 | 仍有大量（`przmc` 3424、`prx` 2930、`prsx` 1086、`prvib` 528 …） | 16 个 `.vsp`、17 张谱；`imgalp` 4805、`imgy` 4360、`imgx` 2414、`imgscalex` 1013、`imgrot` 816 |

**官方文档**：`E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2\documents\Custom Gimmick说明.md`
（38.8 KB，含：字幕效果 / 背景 / 图片插入 / 滤镜 shader / 粒子 / 轨道Gimmick / Note效果 / 变速(SV)）

`.vsp` 的结构（文档原文）：

```
#Layer
[图层名],[图层优先级]          // 值越大越靠上

#Image
[图层名]:
static,[图像名],[源图像路径],[图像层级]{,{宽},{高},{所属lane}}
animated,[图像名],[源图像路径],[图像层级],[帧数]{,{宽},{高},{所属lane}}
```

动态图必须是**横向条带**（单帧宽 = 条带宽 / 帧数）。

**对 gmk 阶段的建议**：先做 `.vsp` + `img*`（独立图片，Unity 侧就是 sprite + transform，1 天量级），
再做 legacy `pr*`（需要 RT 捕获 + 裁切 + 正弦着色器，且要处理 UI 遮盖）。
两套都做完，"看着像不像原版"这件事才算闭环——因为现在有 17 张谱用 `img*`、大批谱用 `pr*`。

### 12.1 当前 Unity 实现状态

- `.vsp` 与 `img*` 数据层、静态/动画图片层已完成：`VspCatalog`、`ImageMotionSampler`、`GimmickImageView`。
- 已应用 `imgx / imgy / imgxtime / imgytime / imgrot / imgscalex / imgscaley / imgscaleytime / imgcolrgb / imgalp / imgidx`。
- 层优先级限制为 `±15999`；同层按图片优先级和声明顺序稳定绘制；时间偏移累加器按 `#Layer` 作用域保留。
- `imgskewx / imgskewy` 当前只读取并告警，尚未应用。
- legacy `pr*` proxy 已接入基础管线：`ProxyCompositeView` 将 gameplay 相机渲染到 RT，恢复固定侧边后按 proxy 序号倒序绘制裁切、平移、缩放、旋转和 alpha。
- proxy 捕获使用 `1280×720` RenderTexture；`prrx/prry=180°` 会翻转 UV，不再只改变缩放绝对值。
- 基础 proxy 使用原版仿射顺序 `Translate(output) × Skew × Rotate × Scale × Translate(-47,-82)`；base 的 `prsy` 为 0，custom 读取 `prsy`。
- HUD chrome 已进入 proxy capture；Combo 钻尘与判定字使用独立固定 GUI 层。HUD 底板读取 `uialpha`，combo/判定由 `hide_combo` 独立控制。base/custom 的 `fade_in_track=false`，所以不会随 `uialpha` 一起消失。
- `proxyMode00` 已自动识别；背景模式由 VSM `proxyblackbg` 控制。
- `.vsm` 的 `mpf` 代理回调已接入：`quake / spin3D / wiggle / swirl`，以及
  ramplus 和 00 gimmick 的专用逐帧回调。
- RAM plane、7 个角色 overlay 和 00 blip/saturday Draw-GUI 元素已接入；
  placeholder/缺少素材时跳过。当前语料之外的专项对象仍需继续补齐。
- 谱面文本已接入：支持 `<difficulty>_text_<id>.txt` 和旧版
  `<difficulty>_text.txt`，文本按 beat 选择，使用普通 Draw 对应的
  `RenderPriority.Text = 10`，因此会进入 gameplay/proxy capture，但不进入
  background-only RT。公共构建无 `Content/fonts` 时使用系统字体 fallback。

### 12.2 谱面文本

权威 GML：

```text
gml_Object_o_text_displayer_ext_Create_0.gml
gml_Object_o_text_displayer_ext_Draw_0.gml
gml_Object_o_text_displayer_Create_0.gml
gml_Object_o_text_displayer_Draw_0.gml
gml_Object_obj_custom_gimmick_Create_0.gml  (InitText)
```

文件优先级与原版一致：存在 `<difficulty>_text.txt` 时使用旧版单文本对象，
否则扫描 `<difficulty>_text_<id>.txt`。每行是 `beat,content`，其中的 beat
不是毫秒。扩展文本支持：

```text
{n} -> newline
{comma} -> comma
{t} -> tab
{{ -> {
}} -> }
```

每个 ID 支持：

```text
textX_<ID>      textX_<ID>b
textY_<ID>      textY_<ID>b
textrot_<ID>    textalp_<ID>
textcolrgb_<ID> textscale_<ID>
textsep_<ID>    textmaxwidth_<ID>
textalignv_<ID> textalignh_<ID>
```

默认值：位置和旋转 0、alpha/scale/sep 1、颜色 `0xFFFFFF`、最大宽度
20 字符、纵向 top、横向 center。`textalignv/h` 按原版先 round 再对 3 取模。
旧版单文本使用 `textX/textY/textrot/textalp/textcolhex/textscale`，默认位置
`160,90`，只替换 `{n}`。`textcolhex` 还读取 `col_convertion` 以决定颜色
通道顺序。

`TextCatalog` 负责解析和快照；`TextLayer` 使用 `fnt_monacovs` 的 glyph
metrics 生成世界空间 SpriteRenderer。某 ID 的 alpha 为 0 时直接跳过该 ID，
避免 160 个文本 ID 的谱面在每个高帧率帧里采样全部属性。

### 12.3 全局绘制优先级

`View/RenderPriority.cs` 是 SpriteRenderer 的唯一层级表。VSP `#Layer` 的优先级直接使用，
数值越大越靠前；它与 GameMaker 深度的关系是 `depth = -priority`。

| 优先级 | 原版对象 / 用途 |
|---:|---|
| `1001` | VSP UI 图片 |
| `1000` | `obj_judgement_display` |
| `375` | `o_note_particlesystem`，火花和钻尘 |
| `360` | `o_pressindicator`，按压指示框 |
| `350` | `obj_note_rendering`，普通 note 和未按住 Hold |
| `200` | 血条/状态条 |
| `50` | Angelstar 棋盘 mode 2 |
| `10` | 谱面文本 `o_text_displayer(_ext)` |
| `0` | `o_holdnote_overlay`，轨道底部判定区 |
| `-101` | 渐变色星星 |
| `-150` | `obj_pressed_holds`，活动 Hold body/tail |
| `-200` | `obj_laneoverlay`，轨道主体 |
| `-301` | Angelstar 棋盘 mode 1 |
| `-500 ~ -600` | 发光管线阶段 |
| `-700` | 背景粒子 |
| `-720` | Angelstar 棋盘 mode 0 |
| `-749` | 蒙版星星 |
| `-1000` | 粒子蒙版 |

Gameplay HUD（整屏框、分数、曲名、难度、combo、判定字）使用世界空间 SpriteRenderer，
统一位于优先级 `1000`，因此 VSP `1001` 可以覆盖它。菜单、暂停面板和加载提示仍走 OnGUI，
不属于 gameplay HUD 排序；legacy proxy 的 GUI 捕获规则另在 §11.12 定义。
