# Note 渲染：原版规则 vs KuroakiGimmick vs 我们的实现

> 目标：尽可能还原原版的 note 绘制。
> **版权**：`vivid-stasis-revival/KuroakiGimmick` 仓库**没有 LICENSE 文件**（GitHub API 返回 404，
> 默认即"版权保留"），所以**不能直接拷它的代码**。但它重构的依据是同一份 GML，
> 而这份 GML 在你本地就有——下面所有规则都以 **`E:\datawintest\笔记_all\CodeEntries` 的原版参考实现观察**为准，
> 仓库只用来交叉验证理解（不复制实现）。

---

## 1. 原版绘制逻辑（权威）

文件：`gml_Object_obj_note_rendering_Draw_0.gml`（117 行，逐行都能对上）

### 1.1 坐标与对齐

（原版行为说明，不附代码）

- 判定线的位置由 **`op_note_alignment`** 选项整体平移，单位是原版像素（`3 - 7*align`）。
- 真正的 Y 来自 **mods 系统** `gmlNoteModsY(distance, lane)`：滚动速度、boost、wave、driven 都在里面；
  我们目前用的是线性映射，**这是下一步最大的还原缺口**。
- `distance = note._svCachedDist + visual_offset_ms`：注意用的是 **SV 缓存距离**（变速谱面），不是 `ms - now`。

### 1.2 Hold 的三段式（关键）

（原版行为说明，不附代码）

换算成"屏幕坐标（Y 向下）"的规则：

| 元素 | 位置 | 尺寸 |
|---|---|---|
| 头帽 | 头部时间位置 | 原图 1:1（7px 高） |
| 尾帽 | 尾部位置 **再 +6px**（往下） | 原图 1:1 |
| 身体 | 从 `尾+4` 开始 | 高度 `|头-尾| - 7`，横向 1:1 |

**绘制顺序是 body → head → tail**（先画身体，再盖两端）。

`KuroakiGimmick` 的 `NoteSkin.Hold()` 用不同写法描述了同一件事（可作交叉验证）：
尾锚点 +6、body 从 `top+4` 到 `bottom-3`、按住时两个锚点截到 140 并把 body 延伸到判定线 144、
body 裁到可见区间后按比例取 UV 子区间（**平铺/截取，不是整条拉伸**）。

### 1.3 每种类型用哪张图

`lane_sprites` 在 `obj_note_rendering_Step_0` 里按轨道类型初始化：

| 轨道 | `[0]` | `[1]` | `[2]` | `[3]` | `[4]` |
|---|---|---|---|---|---|
| 键轨 0–3 | chip | hold_start | hold_body | hold_end | chip_mine |
| bumper 4–6 | bumper | bumper_timing | bumper_mine | — | — |

**注意 `draw_sprite_ext` 的第 2 个参数是 `subimg`（帧号），不是缩放**：

（原版行为说明，不附代码）

所以 **chip / hold 主体 / mine 的帧 0 = 左半边（蓝）、帧 1 = 右半边（粉）**，
实测贴图颜色：chip 帧0 `(209,224,251)`、帧1 `(251,209,229)`；
hold 主体 帧0 `(182,192,255)`、帧1 `(255,182,201)`。
原版截图里的左右颜色差就是这么来的（不是 alpha 混合，贴图 alpha 全是 255）。

bumper 的 3 帧是 **L/M/R 三种，宽度 52/107/53，共用 origin x=53**，靠 `subimg = lane-4` 选。

对应绘制分支（`case` → 图）：

| 内部 type | `.vsc` type | 用图 |
|---|---|---|
| 0 | 0 | `[0]` chip |
| 3 | 2 | `[2]` body + `[1]` head + `[3]` tail |
| 4 | 1 | `[0]` bumper |
| 5 | 6 | `[4]` chip_mine |
| 6 | 7 | `[2]` bumper_mine |
| 7 | 8 | `[1]` bumper_timing |

### 1.4 镜像

`draw_sprite_ext(sprite, xscale, ...)` 的 xscale 参数：

- 键轨：`i >= 2` → **lane 2、3 水平镜像**
- bumper：`i - 4`（参考实现观察把 `(i-4) >= 2` 压成了 `i-4`）→ **只有右 bumper（i=6）镜像**

### 1.5 剔除（和我们修的那个 bug 同源）

（原版行为说明，不附代码）

对 hold 用的是 **`endypos`（尾巴）**——和我们现在的 `visibleUntil = max(Ms, End)` 一致。

### 1.6 透明度

每帧按 `cc.mod_notealp * mod_notealpind{i}` 传 alpha，支持逐轨透明度 mod。

---

## 2. 我们现在的实现差在哪

| 项 | 原版 | 我们 | 差距 |
|---|---|---|---|
| Note motion | `gmlNoteModsX/Y`、`freeze`、`notealp`、`noterot` | ✅ 逐帧快照驱动普通 note、Hold 和命中特效；GML 数值 Oracle 已通过 | `.vsv` 与逐帧 MPF 仍待接 |
| hold 尾锚点 | 尾位置 **+6px** | 无 | 6px（1080p 下 ~36px） |
| hold body 内缩 | 头 +4 / 尾 -3，高度 `len-7` | ✅ 普通 Hold 使用相同内缩；活动 Hold body 延伸到判定线 | 已对齐 |
| hold body 平铺 | UV 截取（贴图按比例裁） | 纯色拉伸 | 有贴图后必须改 |
| 按住状态 | 锚点截到判定线 140 / body 到 144，尾帽不画 | 头帽贴判定线 | 接近，但 body 未截断 |
| 每类型图 | 7 种（chip/hold×3/mine/bumper×3） | 程序化色块 | 等美术 |
| 镜像 | lane2/3 + 右 bumper | 无（色块对称，暂时无影响） | 等贴图 |
| 深度排序 | body→head→tail，整体在判定线之上 | 同 | ✅ |
| 剔除 | 按远端 | ✅ 已按 `max(Ms,End)` | ✅ |
| 对齐选项 | `op_note_alignment`（3-7n px） | 无 | 次要 |

---

## 3. 建议的还原顺序

1. **hold 锚点/内缩**（本轮已做，见 §4）：便宜、立刻看得出。
2. **mods 滚动与视觉属性**：`scrollspeed / velocity / scrollind / yoffset(+ind) / boost / wave / driven / xoffset(+ind) / beat / noterot / notealp(+ind) / freeze / drawuntil` 已完成。
3. **已完成**：动态背景粒子、独立 `.vsp / img*` 图片层；下一项是 legacy proxy。
4. **`.vsv` 兼容**：原版 `o_scrollSpeedHandler.warpedTime` 与 `.vsm velocity` 是两套机制；
   当前语料没有 `.vsv`，本轮明确使用恒等距离映射并告警。
5. **贴图/按住态细节**：继续按 §1.3 与 §1.2 对拍 UV、身体内缩和按住截断。

---

## 4. 完整通用 NoteMotion 已实施

来源优先顺序：原版 `csmNoteMods.gml` / `obj_note_rendering_Draw_0.gml` 为权威，
KG `Core/Timing/NoteMotion.cs` 与 `SceneRenderer.Playfield.cs` 用于移植结构和已整理的常量。

当前数据流：

```csharp
var motion = NoteMotionSampler.Sample(app.Vsm, app.VisualTimeMs, settings.NoteSpeed);
view.Render(app.VisualTimeMs, motion);
```

- 每帧只做一次时间轴查询，随后对 7 条轨道预计算参数。
- `Y = gmlNoteModsY(distance, lane)`；Hold 尾使用各自距离和同一轨道参数。
- `X = gmlNoteModsX(lane, distance)`；普通 note 和 Hold 使用同一横向位置，命中特效也读取同一位置。
- `noterot` 应用于一次性 note；Hold body/端帽保持原版角度 0。
- `freeze` 只替换 note 距离使用的时钟；判定和 Hold tick 继续使用真实时间。
- 判定线和打击特效都使用 `TARGET_Y_POS()` 的 `driven` 修正。
- 负滚动、零滚动和 Hold 可见性使用保守距离与逐帧快照，不保存帧间积分状态。
- note 生命周期只跟随 `lane.nextNote`：普通 note 判定后消失；Hold 头判定后由活动 Hold 运行时继续绘制。
  Y 坐标不参与销毁判断，因此负 velocity 或大 yoffset 把尚未判定的 note 放到判定线另一侧时不会提前消失。
- 活动 Hold 不经过普通 note 的屏幕外剔除；未按住 Hold 按 GML 交换交叉头尾，活动 Hold 只把头部
  夹到 `y=140` 并保留尾部真实投影，防止 velocity/yoffset 在判定瞬间把两个锚点夹成零长度。
- 活动 Hold 的 body 下边界补到 `y=144` 判定线，避免 body 在 `y=140` 提前结束形成横向接缝。
- 活动 Hold 的 end sprite 在落到判定线时立即隐藏；body 与端帽额外重叠 1 个逻辑像素，避免 Point 采样下露出接缝。
- Hold body 在屏幕空间裁剪为 `y >= judgementLineY`；端帽只有完整位于判定线上方时才绘制，任何部分都不会进入线下区域。

验证入口：

```powershell
python tools\vsm_note_motion_oracle.py
```

Oracle 独立按 GML 重算；53 张当前匹配且使用 NoteMotion 的谱面、102,723 个去重采样点
均通过，mod 容差 `1e-6`、Y 容差 `1e-4`。

## 5. `.vsp / img*` 独立图片层已实施

权威实现为 `o_sprite_drawer_manager_Create_0.gml`、`o_csm_sprite_drawer_Create_0.gml`
与 `o_csm_sprite_drawer_Draw_0.gml`。加载入口优先找同难度 `.vsp`，再回退 `GLOBAL.vsp`。

- 支持 `#Layer`、`static`、横向 `animated`、可选宽高/轨道，以及声明顺序稳定排序。
- 默认值为 `imgx=160 / imgy=90 / imgrot=0 / imgscalex=imgscaley=1 / imgcolrgb=0xFFFFFF / imgalp=1 / imgidx=0`。
- 图片时间轨道为 `imgxtime / imgytime / imgscaleytime`；未写入时保留同层上一张图的状态，这是原版循环变量作用域。
- `GimmickImageView` 按 VSP 层优先级映射 SpriteRenderer 排序，同层用稳定深度；HUD 仍由 OnGUI 最后绘制。
- 普通 note 使用全局优先级 `350`；活动 Hold body/tail 使用 `obj_pressed_holds` 的 `-150` 层。
- 同一优先级内按 lane、note 顺序及 body/head/tail 部件写入稳定 z；bumper 原版中心是 `137/160/183`。
- Gameplay HUD 使用 `obj_judgement_display/cc` 的 `1000` 层，VSP `1001` 图片位于其上。
- `.vsp` 资源在提交新局前检查存在性、PNG/JPEG 尺寸、解码预算和横向条带整除；失败保留旧局。
- 本轮不应用 `imgskewx / imgskewy`，检测到时产生明确兼容告警；legacy proxy 与 RenderTexture 不在此层。

验证入口：

```powershell
python tools\vsp_image_motion_oracle.py
```

当前 13 张图片谱、1,551 个实例、51,128 条事件、157,248 个采样时间点通过扫描；
1,232,364 个 C# 图片姿态与独立 Python GML Oracle 误差为 0，坐标容差 `1e-4`。
