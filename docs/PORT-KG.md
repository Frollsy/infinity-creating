# 从 KuroakiGimmick 能移植什么（分析记录）

> 仓库：<https://github.com/vivid-stasis-revival/KuroakiGimmick>
> 本地：`E:\KuroakiGmk-src`（`git clone --depth 1`，2026-10-29）
> 已安装版本（含 Assets）：`E:\KuroakiGmk`（`Assets/` 里有 Notes、Shaders、GameUI、Gimmicks、NoteSkinFull 等原始素材）
>
> **许可证注意**：仓库里**没有**项目级 LICENSE 文件（只有第三方库的 LICENSE）。作者在聊天里说过 WTFPL，
> 但**发 beta/公开前需要按仓库现状再确认一次**，或者在 README 里写清来源与许可。

---

## 1. KG 是什么

C# / .NET 8（可选 net9）实现的 **Vivid Stasis 谱面编辑器 + 预览器**，自带：

- 自己的 VSC/VSM 解析与**导出**（`Core/Parsing`、`Core/Export`、`Core/Editing`）
- **时间轴与 mod 求值**（`Core/Timing`，含 MPF 脚本语言）
- **场景渲染器**（`Graphics/Scene`，SDL3 GPU，播放预览与视频导出共用）
- **gmk（CGMK）对象系统的 C# 模型与校验**（`Core/Definitions`、`Core/Assets/NativeGimmickProfile.cs`）
- HUD 文本/字体渲染（`Graphics/Text`）
- 编辑器 UI（`UI/Viewer*.cs`）

关键判断：**渲染层是 SDL3 + 自己的 GPU 抽象，不能直接搬到 Unity**；但**数学、状态、常量、语义**都可以直接读、
大部分是纯 C#（`Core/*`），可以整段复制进我们的 `Play/`、`Chart/` 层。

---

## 2. 目录地图

```
src/
  Core/           纯 C#：解析、时间轴、定义、资产配置、项目/会话
    Timing/       Timeline、NoteMotion、MPF 脚本、各种 gimmick 时间轴
    Definitions/  gmk 对象定义、校验、粒子发射器、绘制描述
    Assets/       NoteSkinProfile、GameFxProfile、NativeGimmickProfile、JacketAssets…
    Parsing/      VSC/VSM/ModCatalog/ModWeights
    Export/       谱面导出
  Graphics/       渲染（SDL3 GPU）
    Scene/        SceneRenderer 各分部：Playfield、Judgment、Particles、ProxyGeometry…
    Effects/      gmk 特效渲染器（Native/Custom、LayeredParticles、DirectionalDust）
    Notes/        NoteSkin、贴图图集
    Text/         GameUiRenderer、UiFont、SceneFont
  Bridge/         Rust 引擎桥（`kg_native_core.dll`）
  Native/         SDL3 绑定
  UI/             编辑器界面
```

---

## 3. 移植矩阵

| 子系统 | KG 里的位置 | 我们的对应位置 | 可移植性 | 优先级 |
|---|---|---|---|---|
| **打击特效（判定框 / 火花 / 钻尘 / 连击尘）** | `Graphics/Scene/SceneRenderer.Judgment.cs`（254 行，公式全注释） | `View/HitBoxLayer.cs`、`View/SpriteParticleLayer.cs`、`Game.EmitHitParticles` | ★★★★★ 纯公式 + 常量，直接照抄 | **P0** |
| 粒子渲染/批处理 | `Graphics/Scene/SceneRenderer.Particles.cs`（134） | `View/SpriteParticleLayer.cs` | ★★★☆☆ 渲染是 SDL，结构可参考 | P0 |
| 音符滚动公式 | `Core/Timing/NoteMotion.cs`（72） | `Play/NoteMotion.cs` | 已移植（WTFPL 声明） | 完成 |
| **gmk 对象定义 / 校验** | `Core/Definitions/GimmickDefinition.cs`、`GimmickValidation.cs`（532）、`GimmickBehaviorDefinition.cs`、`GimmickScalar.cs`、`GimmickDrawing.cs` | 未来的 `Gimmick/` | ★★★★★ 纯 C# + JSON，语义就是我们要的 | **P1（gmk 里程碑）** |
| gmk 粒子发射器 | `Core/Definitions/GimmickParticleEmitter.cs` | 未来 `Gimmick/` + `IParticleLayer` | ★★★★★ 纯数据 + 60Hz tick 语义 | P1 |
| gmk 原生对象配置 | `Core/Assets/NativeGimmickProfile.cs`（478）、`NativeGimmickCapabilities.cs` | 未来 `Gimmick/` | ★★★★☆ 读 JSON 映射，可整段搬 | P1 |
| gmk 渲染器结构 | `Graphics/Effects/NativeGimmickRenderer*.cs`、`CustomGimmickRenderer.cs` | 未来 `View/Gimmick*.cs` | ★★★☆☆ 结构可参考，绘制要重写 | P1 |
| **proxy 几何** | `Graphics/Scene/ProxyGeometry.cs`（204）、`SceneRenderer.ProxyGuides.cs` | `View/GimmickLayer.cs`（空壳） | ★★★★☆ 视口/裁切/矩阵的数值逻辑可搬 | P1 |
| 时间轴 mod 求值 | `Core/Timing/Timeline.cs`、`MpfScriptTimeline.cs`、`MpfScriptLanguage.cs` | 未来 `Play/Timeline.cs` | ★★★★☆ 纯 C#；MPF 是 KG 扩展，可后置 | P1 |
| gimmick 专用粒子时间轴 | `Core/Timing/DirectionalDustTimeline.cs`、`CustomStarTimeline.cs`、`Core/Timeline/LayeredParticlesState.cs` | 未来 `Gimmick/` | ★★★★☆ 确定性、可 seek，正好补我们的回放需求 | P2 |
| **皮肤** | `Core/Assets/NoteSkinProfile.cs`（574）、`GameFxProfile.cs`（484） | `View/SkinProvider.cs` | ★★★★☆ 配置解析可搬，贴图换成我们的 Resources | P2 |
| **HUD 文本/字体** | `Graphics/Text/GameUiRenderer*.cs`、`UiFont.cs`（270） | `View/HudView.cs`、`View/BitmapFont.cs` | ★★★★☆ 字模度量/排版逻辑可对照；我们已自己实现一版 | P2 |
| 判定/计分 | `Core/Score*`（`ScoreState`、Hit 流） | `Play/PlaySession.cs` | ★★★☆☆ 语义对照（尤其 hold tick / mine） | P2 |
| VSM 读写与批量编辑 | `Core/Editing/VsmDocument.cs`（31KB）、`Core/Export/ChartExport.cs` | 无 | ★★★★☆ 将来做 `.vsm` 解析/导出可直接用 | P3 |
| MPF 脚本 | `Core/Timing/MpfScriptLanguage.cs`（24KB） | 无 | ★★☆☆☆ KG 独有扩展，非原版 | P3 |
| 编辑器 UI | `UI/*` | 无 | ✗ 不移植 | — |
| SDL3 / Rust 桥 / GPU shader / NativeAOT | `Native/`、`Bridge/`、`Graphics/SdlGpu` | Unity | ✗ 不移植 | — |

---

## 4. P0：打击特效（现在就能逐字对齐）

`SceneRenderer.Judgment.cs` 把我们缺的东西全写清楚了，而且**每条都标了 GML 出处**。

### 4.1 生命周期单位（关键）

原版粒子系统每帧 `alpha -= delta_s * 240 / lifetime`，所以：

```
存活秒数 = lifetime / 240
```

| 常量 | 值 | 秒 |
|---|---|---|
| `NoteParticleLife` | 50 | 0.208 s |
| `DustLife` | 75 | 0.3125 s |
| `WideDustLife` | 70 | 0.29 s |
| `ComboDustLife` | 70 | 0.29 s（α 起点 0.5 → 0.146 s） |
| `IndicatorLife` | 0.5 s | 增长 1/3 s、1/6 s 后淡出 1/3 s |

### 4.2 音符火花 `DrawHitNoteParticles`

```
alpha  = 1 - age * 240 / 50
half   = 4 * alpha                     // 4×4 sprite，缩放 2α
travel = 240 * age                     // 恒定速度
vx     = (hash*2 - 1) * 0.75
vy     = (hash*2 - 1) * 0.40
frame  = 判定档位（sp_noteparticle 五帧：淡黄/亮黄/绿/青/红）
angle  = 45°
count  = 7
```

### 4.3 钻尘 `DrawHitDust`

```
fade   = 240 / life
alpha  = start - age * fade            // start = 0.8（命中）/ 0.5（连击）
travel = 240 * (start*age - fade*age²/2)   // 速度每帧乘 alpha → 位移是积分
vx     = hash * 0.5 * xspd             // 命中 xspd = ±0.4
vy     = hash * 0.5 * yspd             // 命中 yspd = -1.3
tex    = dust[(hash*5) % 4]            // irandom(3) 再绕回，第 0 帧概率翻倍
rect   = (cx + vx*travel - 4, cy + vy*travel - 4, 9, 9)
```

### 4.4 判定框 `DrawHitIndicator`

```
grow  = outExpo(age / (1/3))
alpha = age < 1/6 ? 1 : 1 - outExpo((age - 1/6) / (1/3))
dx    = (wide ? 27 : 15) * grow
dy    = 7 * grow
x1 = round(cx - dx); x2 = round(wide ? cx + dx : cx - 1 + dx)
y1 = round(cy - dy); y2 = round(cy + dy)
// y2 - y1 <= 1 时不要画左右竖边（负高度）
```

### 4.5 宽键（bumper）与 hold

- 宽键：火花 3 簇（`cx + {-1,0,1} * 22`）；钻尘按轨道朝外甩 `±5 / ∓0.4`（横向速度是常规的十几倍）
- hold 节拍点：**只有两簇钻尘**，没有框、没有火花
- 连击尘：4 簇，`y = 16`，`vx = ±1`、`vy = ±0.4`、count 2、α 0.5、白色，画在 HUD 层

### 4.6 判定线的 driven 修正

```csharp
JudgmentLineY = 144 - driven * bpm/60 * scrollspeed * velocity * 22
```

我们目前固定 144；等接 mod 时必须用这个（特效在创建时取一次，之后不跟随）。

### 4.7 我们的现状 vs KG

| 项 | 我们 | KG/原版 |
|---|---|---|
| 火花数量 | 7/侧 ✔ | 7/侧 |
| 火花寿命 | 1.0 s（线性淡出） | 0.208 s，α = 1-age*240/50 |
| 火花缩放 | 固定 1.0 | 2α（边缩边淡） |
| 火花位移 | 速度×时间 | 同（240×age）✔ |
| 钻尘寿命 | 0.8 s | 0.3125 s，α = 0.8-age*240/75 |
| 钻尘位移 | 匀速 | 积分（越淡越慢） |
| 判定框 | ✔ 一致 | — |
| 宽键火花 | 2 簇（复用普通路径） | 3 簇 ±22 |
| 宽键钻尘 | 普通参数 | vx ±5、vy ∓0.4 |
| hold tick | 无特效 | 两簇钻尘 |
| 连击尘 | 未做 | 4 簇 @ y=16 |
| 随机数 | `UnityEngine.Random`（每帧不同） | 由判定时间导出的 **hash**（确定性、可回放） |

**结论**：把 `age` 闭式 + hash 种子搬过来，特效就同时变成"和原版一致"且"可回放/可对拍"。

> **状态：P0 已落地（2026-10-29）**
> `View/HitParticles.cs`（新）+ `View/HitBoxLayer.cs`（改为 age 闭式）已按 §4 全部重写：
> 火花 `α = 1 - age*240/50`、缩放 `2α`；钻尘 `α = 0.8 - age*240/75`、位移取积分；
> 宽键 3 簇火花 + 侧向钻尘（±5/∓0.4）；连击尘 4 簇 @ y=16；随机数换成 `Timeline.Hash`（确定性）。
> `SpriteParticleLayer.cs` 已删除。判定层已补 `HitKind`（Chip / Wide / HoldHead / HoldTick / HoldTail / Mine），
> 特效按 KG 的分支走：hold 节拍点只有两簇钻尘、地雷只有命中（miss）才闪框、其余有框 + 火花 + 钻尘。

---

## 5. P1：gmk 里程碑能直接吃的部分

| 需要的能力 | KG 文件 | 说明 |
|---|---|---|
| 对象/行为/信号的数据模型 | `Core/Definitions/GimmickDefinition.cs` + `GimmickBehaviorDefinition.cs` + `GimmickScalar.cs` | JSON 结构，可直接作为我们的 `.gmk` 模型 |
| 参数校验与单位换算 | `GimmickValidation.cs`（532） | 拍↔毫秒、60Hz tick↔秒、越界钳制 |
| 粒子发射器定义 | `GimmickParticleEmitter.cs` | 区域、间隔 mod、每发数量，正好对上 `IParticleLayer` |
| 原生对象能力表 | `NativeGimmickProfile.cs` + `NativeGimmickCapabilities.cs` | 每个 CGMK 对象支持哪些字段 |
| 绘制描述 | `GimmickDrawing.cs`、`GimmickTextOverlay.cs`、`GimmickRoomLayer.cs` | 文本层、房间层、绘制顺序 |
| proxy 几何 | `ProxyGeometry.cs` + `SceneRenderer.ProxyGuides.cs` | 视口裁切/矩阵/alpha，接我们的 `IGimmickLayer` |
| mod 时间轴 | `Core/Timing/Timeline.cs` | `Get(mod, time)` 的求值、BV 曲线等 |

---

## 6. P2：皮肤与 HUD

- `Core/Assets/NoteSkinProfile.cs`：皮肤配置（stopmotion / extendnova / stargazers 的贴图与参数）→ 我们的 `SkinProvider`
- `Core/Assets/GameFxProfile.cs`：打击/判定特效的资源绑定 → 我们的粒子与判定字
- `Graphics/Text/GameUiRenderer*.cs` + `UiFont.cs`：HUD 排版、字模度量、对齐 → 我们 `HudView` / `BitmapFont`
  （我们已经用 `fnt_credits`/`fnt_monacovs` 实现了一版，可对照他们的度量算法修正）

---

## 7. 不建议移植

| 模块 | 原因 |
|---|---|
| `Native/`、`Bridge/`、`kg_native_core.dll` | SDL3 + Rust 引擎，与 Unity 无关 |
| `Graphics/SdlGpu/`、`Shaders/` | 自家 GPU 抽象，Unity 有 URP/Built-in 等价物 |
| `UI/Viewer*.cs`（编辑器） | KG 的编辑器，我们不重造编辑器 |
| `Core/Timing/MpfScriptLanguage.cs` | KG 独有扩展，非原版语义 |
| `App/Program.cs`、NativeAOT 配置 | 启动器/打包相关 |

---

## 8. 建议的落地顺序

1. **打击特效对齐**（0.5 天）：按 §4 把 age 闭式、hash 种子、寿命/缩放/积分位移、宽键 3 簇、hold tick、连击尘全部换成 KG 的写法。
2. **确定性粒子层**（0.5 天）：粒子改为 `(birth, seed)` 推导位置，支持暂停/拖动时间轴后画面一致（对拍、录像都靠这个）。
3. **gmk 数据模型**（2–3 天）：先搬 `GimmickDefinition/Validation/ParticleEmitter`，用 `IParticleLayer` 接上发射器，纯数据先行、不碰渲染。
4. **proxy**（2 天）：`ProxyGeometry` + 我们的 `IGimmickLayer`，先做矩形裁切 + 平移/缩放/旋转，再上 shader。
5. **皮肤/FX 配置**（1–2 天）：`NoteSkinProfile`/`GameFxProfile` 的选择与回退。
6. **HUD 文本对齐**（0.5 天）：用 `UiFont` 的度量修正我们的行距/对齐。

---

## 9. 附：素材位置

`E:\KuroakiGmk\Assets` 已含安装版的资源树，可直接取：

```
Notes/           音符贴图（含 NoteSkinFull 全皮肤）
NoteSkinFull/    多套皮肤
Shaders/         gmk 用的 shader 源（bloom、proxy、sine…）
GameUI/ HUD 资源
Gimmicks/        原生 gmk 对象资源
GameCommon/ GameFX/ RoomFX/   公共与特效资源
Fonts/ SceneFont/             字体
```

导出到我们游戏根目录 `Content/Play` 时，直接保留原始 PNG（运行时 Point、不压缩加载）。
