# 架构：分层、原则与重构计划

> 这份文档的目的只有一个：**在功能还少的时候把"缝"留对**，避免以后为了加音频/gmk/选曲/结算而反复重构。
> 原则不是"提前写很多抽象"，而是**结构留缝、功能不预支**。

---

## 1. 原则

### 1.0 这是移植，不是重写

原版有明确实现的系统（判定、滚动、HUD、gmk、结算、设置），**照着 GML 逐行移植**：

- 函数/对象命名对齐原版（`o_combodisplay`、`handle_judgement`、`gmlNoteModsY`、`sp_combofont_newer`…），
  这样对着 `原版游戏数据` 参考实现观察代码能一行行核。
- 常量、窗口、符号方向、边界条件**照抄**；原版有 bug/怪癖的，先照抄并在 `docs/JUDGEMENT.md` 记一行，
  不要"顺手修正"。
- 只在**分层与可测试性**上做必要的 C# 化：纯逻辑与 Unity 解耦（`Play/`、`Chart/`、`App/`），
  渲染/输入/音频留在 Unity 层。
- 反例：自己发明一套"更好的"判定流程、自创布局常量、把原版的 `-7` 间距改成"看起来更舒服"的值。

判断标准：**这个行为和原版不一样，是我刻意的，还是我不知道原版怎么做的？**
只有前者允许存在，并且要写进文档。

### 1.1 结构留缝，功能不预支

- **留缝**：一个未来确定要做、而且会横切多个系统的能力（时钟、素材、应用流程、gmk 图层），
  现在就把"接口/边界"切出来，哪怕实现是空的。
- **不预支**：具体功能（mod 求值、vsp 加载、皮肤全家桶、结算逻辑）等到对应里程碑再写，
  现在不写"可能用到"的代码。

判断标准：**这条缝现在切要多久，以后切要多久？**
现在 30 分钟、以后 3 天的 → 现在切；现在 3 天、以后 3 天的 → 不做。

### 1.1a 按"年龄"推导的特效必须在时间轴跳转时清空

判定框、粒子这类特效不保存速度积分，而是存 `BirthMs`、每帧用 `age = now - birth` 求位置/缩放/透明度
（见 `View/HitParticles.cs`、`View/HitBoxLayer.cs`）。这样暂停、拖动、录像对拍都能复现同一帧，**但有一个前提**：

> 时间轴只向前走。

切歌、重开、seek 都会让时钟**往回跳**（新谱面从负数开始），此时旧特效的 `age` 变成大负数，
`alpha`、`size` 会被算成巨大的值（粒子瞬间放大），等时钟再次越过旧的 `BirthMs` 它们还会"重播"一次。

规则：

1. **`ChartStarted` 必须清空所有 age 驱动的特效**（`HitFx.Clear()` / `HitBoxes.Clear()`）；
2. 每个 age 驱动层都要有 `age < 0` 的守卫（防御其它时钟回跳）；
3. 池化渲染器复用时必须**重置 `color`/`rotation`/`scale`**，不能依赖上一次的状态
   （否则会串色，比如钻尘的判定色留在火花上）。

### 1.2 逻辑纯 C#，Unity 只在边缘

判定、计分、解析、滚动数学、mod 求值 —— 全部纯 C#，不 `using UnityEngine`。
好处：可以在 batchmode 里跑断言（`ChartTests` 已经这么干了，137/137 + 1,010,000 就是它守住的）。

### 1.3 单一时间源

整个项目**只能有一个**"现在几毫秒"。任何地方再写 `Time.deltaTime` 累加都是 bug 源头
（音频、暂停、重开、变速都会各算各的）。

### 1.4 素材收口

所有贴图/字体通过 `SkinProvider` 从游戏根目录 `Content/` 取，禁止在视图里散落文件读取或
`Resources.Load`。这样发布版不需要把素材嵌入 Unity Resources，替换素材也不需要改渲染代码。

### 1.5 先测试后接 Unity

新系统 = 纯 C# 实现 + 一个能跑的数值断言，然后再接渲染。
（反例：直接把逻辑写进 `Update()`，以后既不能测也不能复用。）

### 1.6 明确不做的（这些也是屎山）

- 不上 ECS / 依赖注入容器 / 全局事件总线；
- 不为"也许会用"的皮肤/特效写框架；
- 不把职责单一、有测试的类（如 `PlaySession` 420 行）强行拆成十个；
- 不为"也许 3D 化"提前改相机/坐标（工程本身就是 3D，随时能换）。

---

## 2. 现状

```
┌─────────────────────────────────────────────────────────┐
│ Game.cs (306)  相机 / 谱面根 / 歌单 / 输入 / 时钟 /      │  ← 上帝对象，债务集中
│                渲染调用 / OnGUI HUD / 判定字缓存          │
├─────────────────────────────────────────────────────────┤
│ View/PlayfieldView.cs (369)  素材加载(11 处) + 布局 +     │  ← 混职责
│                              运动参数 + 绘制             │
├─────────────────────────────────────────────────────────┤
│ Play/PlaySession.cs (420)   判定 + 计分                  │  ✅ 纯 C#
│ Play/NoteMotion.cs (66)     滚动公式                     │  ✅ 纯 C#
│ Chart/VscChart.cs (133)     解析                         │  ✅ 纯 C#
│ Chart/ChartLibrary.cs (116) 扫描 + 元数据                │  ✅ 纯 C#
└─────────────────────────────────────────────────────────┘
```

**债务只有两处**（不是代码烂，是边界没切）：

1. `Game.cs` 一个文件管 6 件事，而"选曲 / 设置 / 结算"还要往里塞；
2. `PlayfieldView` 同时管素材、布局、运动参数、绘制；beta 换素材、以后接 gmk 都得动它。

**时钟**藏在 `Game.Update()` 的一行 `nowMs += Time.deltaTime * 1000`（`Game.cs:152`），
而音频必须换成 `AudioSettings.dspTime` —— 这就是为什么要先切它。

---

## 3. 目标结构

```
Assets/Scripts/
  App/
    AppController.cs     状态机：Boot → SongSelect → Play → Results → ...
    ITimeSource.cs       时间接口（唯一时间源）
    SongClock.cs         手动时钟（现在）+ 以后加 AudioClock
    AppSettings.cs       offset / noteSpeed / 音量 / 键位 / 分辨率
  Chart/
    VscChart.cs          纯 C#：音符 + BPM 事件
    ChartLibrary.cs      纯 C#：扫描 Charts/ + 元数据
    BpmTimeline.cs       （G1）beat ↔ ms
    VsmParser.cs         （G2）gimmick 指令
    VspCatalog.cs        （CGMK）图片声明、资源预检和稳定层排序
  Play/
    PlaySession.cs       纯 C#：判定 + 计分
    NoteMotion.cs        纯 C#：滚动公式
    ModState.cs          （G3）mod 运行时快照
  View/
    PlayfieldView.cs     只画：读快照 → 画
    RenderPriority.cs    GMK/VSP 共用的全局绘制优先级
    SkinProvider.cs      素材唯一入口（dev / beta 两套 root）
    HudView.cs           OnGUI 菜单/暂停与无素材 HUD 回退
    HudSpriteView.cs     参与 GMK 排序的世界空间 gameplay HUD
    GimmickLayer.cs      （空壳）RT 捕获 + crop + transform 的接口
  Editor/
```

**职责红线**

| 类 | 应该知道 | 不应该知道 |
|---|---|---|
| `PlaySession` | 音符时间、窗口、输入 | Unity、渲染、贴图 |
| `PlayfieldView` | 怎么画、画在哪 | 游戏规则、谱面从哪来、素材从哪加载 |
| `SkinProvider` | 素材名 → Sprite/Clip | 渲染顺序、游戏状态 |
| `AppController` | 现在处于哪个状态、该切到哪 | 怎么画、怎么判定 |
| `SongClock` | 时间 | 其他一切 |

---

## 4. 硬规则（可 grep 检查）

| 编号 | 规则 | 检查方式 |
|---|---|---|
| R1 | 逻辑层不许 `using UnityEngine` | `Play/` `Chart/` 下 grep |
| R2 | 时间只来自 `ITimeSource` | grep `Time.deltaTime` 应只剩时钟实现内部 |
| R3 | 素材只经 `SkinProvider` 从根目录 `Content/` 读取 | grep `Resources.Load` 应为空 |
| R4 | 渲染只读快照，不改游戏状态 | 代码评审 |
| R5 | 新系统先有纯 C# 断言 | `ChartTests` 扩展 |

提交前清单：

- [ ] 新增了 `Time.deltaTime`？→ 不允许（除非在 `SongClock` 里）
- [ ] 新增了 `Resources.Load`？→ 改为 `SkinProvider` 的外部 `Content/` 读取
- [ ] 逻辑层 `using UnityEngine`？→ 拆出去
- [ ] 新模块有纯 C# 测试？→ 加进 `ChartTests`
- [ ] `ChartTests` 还是 137/137 且 `1,010,000`？

---

## 5. 重构步骤（一次性，约半天，行为不变）

| 步骤 | 内容 | 涉及文件 | 验收 |
|---|---|---|---|
| **A1** | 时钟：`ITimeSource` + `SongClock`，`Game` 不再自己累加 | 新增 2，改 `Game.cs` | ✅ 已完成：暂停/继续/重开不变；全项目只剩时钟实现里有 `Time.deltaTime` |
| **A2** | 素材：`SkinProvider` 收口，后改为游戏根目录 `Content/` 外部加载 | 新增 1，改 `PlayfieldView` `Game` | ✅ 已完成：构建不再嵌入素材；`-placeholder` 仍可预览占位态 |
| **A3** | HUD：`HudView` 从 `Game.cs` 搬出（`HudState` 快照） | 新增 1，改 `Game.cs` | ✅ 已完成：HUD 显示与之前逐像素一致（截图对比） |
| **A4** | 流程：`AppController` 状态机（Boot/SongSelect/Play/Results），`Game` 退化成装配 | 新增 2，改 `Game.cs` | ✅ 已完成：`Game.cs` 308→167 行；切歌/切难度/重开/暂停走状态机；回归通过 |
| **A5** | gmk 接口：`GimmickCrop` + `GimmickTransform` + `IGimmickLayer`（空实现） | 新增 2，改 `PlayfieldView`（暴露 `Gimmicks` 属性） | ✅ 已完成：`ChartTests` 增加 4 条 crop 断言（全部 ok）；不参与渲染 |

**总验收**：`ChartTests` 仍是 `parsed=137 parseErrors=0 mismatches=0` + `perfect=True score=1010000`；
截图与重构前逐帧一致。

---

## 6. 未来系统的接入点（每个只需改 0–1 个现有文件）

| 未来系统 | 新增 | 需要改动的现有文件 |
|---|---|---|
| 音频（M1） | `AudioClock : ITimeSource` + 解码器 | `Game` 里把 `SongClock` 换成 `AudioClock`（1 处） |
| gmk 解析（G1/G2） | `BpmTimeline` `VsmTimeline` `VspCatalog` | `AppController` 解析并提交新局（1 处） |
| gmk 运行时（G3） | `ModState` | `PlaySession` 读快照（1 处） |
| gmk 渲染（G4） | `GimmickLayer` 实现 | `PlayfieldView` 在末尾加一层（1 处） |
| 选曲 / 设置 / 结算（M2/M3） | `SongSelectView` `SettingsView` `ResultsView` | `AppController` 加状态（1 处） |
| 皮肤系统 | `SkinProvider` 加 skin 维度 | 0 |
| 素材重绘（beta） | 换 `SkinProvider` 的 root | 0 |
| 3D / 相机演出 | — | `PlayfieldView` 的根节点（1 处） |

**判据**：如果某个未来系统要改 5 个以上现有文件，说明缝没留对，先补缝再写功能。

---

## 7. 当前不做的事（避免过度设计）

- mod 求值引擎、vsp 加载器、粒子系统：等 gmk 里程碑；
- 音频跳转/变速（`jumpto_*` / `playspeed`）：等音频层落地后再评估；
- 多语言：明确暂不做（见 roadmap）；
- UI 框架（UI Toolkit / 自绘系统）：现在 OnGUI 够用，选曲阶段再选型。


---

## 9. 命名（Infinity/Creating）

| 用途 | 值 |
|---|---|
| 品牌 / 展示名 | Infinity/Creating |
| 技术名（exe / 数据目录 / 命名空间） | InfinityCreating |
| 日志前缀 | [Infinity/Creating] |
| 编辑器菜单 | Infinity/Creating/Run chart tests |
| 构建命令 | -executeMethod InfinityCreating.EditorTools.BuildScript.Build |

规则：**代码里只用 InfinityCreating**（合法标识符），**给人看的地方用 Infinity/Creating**（日志、文档、窗口标题）。
不要在代码里写带斜杠的命名空间或路径。
