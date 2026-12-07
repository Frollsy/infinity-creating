# 交接文档（给下一个会话 / Codex）

> 最新日期化交接：`docs/HANDOFF-2026-11-01.md`。新增内容、当前 Proxy 差异和下一步以该文档为准。
>
> 目标读者：**没有本会话上下文**的代理人。
> 读完这份文档，你应该能在 10 分钟内跑起来、改代码、并知道下一步该做什么。
> 最后更新：2026-10-29（完整通用 NoteMotion 视觉属性完成之后）

---

## 0. 30 秒速览

**这是什么**：Unity 6 项目，把 Vivid Stasis（下称 VS，GameMaker 游戏）的**自定义谱面播放器**重写成一个独立程序。
项目名 `Infinity/Creating`（技术名 `InfinityCreating`，目录 `E:\infinity-creating`）。

**核心原则**：这是**移植**，不是重写。凡是原版（GML）有实现的系统，照着逐行搬，命名对齐原版对象/函数。

**现在能做什么**：

- 扫描 `Custom Songs` 的 137 张谱面，`parsed=137 mismatches=0`
- 自动播放整首、判定/连击/分数与原版一致（`perfect=True score=1010000.0`）
- 音频驱动时基（`AudioSettings.dspTime`），音画偏差实测 0.0ms
- 主界面 / 完整设置 / 列表式选曲，支持中文搜索、难度筛选、曲名与 BPM 排序
- 暂停面板 / 结算页 / 输入偏移 / note speed / 音乐音量 / 显示模式（根目录 JSON 持久化）
- 四主轨键位设置：按键捕获、重复键自动交换、单项/全部恢复默认；支持字母、数字、小键盘和特殊键，bumper 继续由相邻主轨推导
- 现代结算页，包含曲绘、分数、准确率、最大连击、时长和判定分布
- 贴图、字体、设置和上次选曲均独立于可执行文件所在根目录
- “重来”会事务式重读当前 `.vsc`；失败时保留旧局；曲库元数据由选曲页 `F5` 手动刷新
- 2024 版 HUD：四角信息框 + 原版位图字体 + 判定字 + 连击数（sprite font）
- 打击特效：判定框 + 火花 + 菱形尘 + Combo 两侧钻尘（**按 KuroakiGimmick 的闭式公式重写**，确定性可回放）
- 游玩背景钻尘：独立 `o_songgameplay_particlesystem` 移植层，确定性 60Hz 时间轴，支持不显示/强/中/弱
- 背景 jacket 蒙版：`bm_dest_color × bm_zero` 等价乘算；支持 cgmk 的 plaudite/custom 模式、`jacket[id]` 与对应 VSM 切换
- NoteMotion：基础滚动、`xoffset/beat/noterot/notealp/freeze/drawuntil` 每帧求快照，普通 note、Hold 和命中特效共用
- 动态背景粒子：`particlexpower/particleypower` 的 60Hz 累计位移，以及 `pburstleft/right + pburstspeed` 的确定性爆发已接
- note 生命周期按原版 `lane.nextNote` 管理；Y 只决定绘制位置，负 velocity 和 yoffset 不再造成提前销毁或倒序游标
- 活动 Hold 单独绕开 viewport 剔除，未按住时按 GML 交换头尾；活动时只夹头部并保留尾部投影，mod 在判定瞬间变化不会把 body 夹成零长度
- Hold 三段式 body 使用头 `+4` / 普通尾 `-3` 内缩；活动 Hold 向下补到判定线，消除 body 与尾端之间的接缝
- 活动 Hold 端帽到达判定线立即隐藏，body/cap 增加 1px 重叠，修复端帽在线下停留和 Hold 身体缝隙
- Hold body 和两侧端帽统一裁剪到判定线上方；中心点未越线但端帽下边缘越线时也已隐藏
- NoteMotion 数值 Oracle：53 张目标谱、102,723 个去重采样点，独立 GML 公式对拍 `mismatches=0`
- 四主轨键位：支持完整键盘、小键盘与特殊键；重复键自动交换，旧存档自动迁移
- Beta 0.0.1：`Release/InfinityCreating-beta0.0.1-win64.zip`；默认 Auto 素材模式，无 Content 使用程序化素材
- 性能收尾：曲绘 LRU/缩略图缓存、AudioClip 离场释放、失焦自动暂停、输入和 playfield 热路径优化

**下一步**（详见 §10）：legacy proxy → 完整 gmk 数据/渲染；`.vsp`/`img*` 图片层已完成。

**版本库**：私有仓库 `https://github.com/Frollsy/infinity-creating`，默认分支 `main`。

---

## 1. 环境与命令

### 1.1 关键路径

| 用途 | 路径 |
|---|---|
| 工程根 | `E:\infinity-creating` |
| Unity 编辑器 | `D:\unity6000058f2\Editor\Unity.exe`（Unity 6，6000.0.58f2） |
| 构建产物 | `E:\infinity-creating\Build\InfinityCreating.exe` |
| 外部素材 | `E:\infinity-creating\Content\`（构建时复制到 `Build\Content\`） |
| 外部存档 | `E:\infinity-creating\Save\InfinityCreating.json`（构建版为 `Build\Save\...`） |
| 测试报告 | `E:\infinity-creating\TestReport.txt`（每次跑测试覆盖） |
| 玩家日志 | `%USERPROFILE%\AppData\LocalLow\InfinityCreating\Infinity Creating\Player.log` |
| 谱面数据 | 默认 `D:\Steam\steamapps\common\vividstasis\Custom Songs`（110 首 / 137 张谱） |
| 便携谱面目录 | `E:\infinity-creating\Charts\<song>\<diff>.vsc`（存在且有子目录时优先） |
| 原版 GML 参考实现观察 | `E:\datawintest\笔记_all\CodeEntries`（4901 个 .gml） |
| 原版资源导出 | `E:\datawintest\sprites\Sprites`（PNG，按 sprite 名_帧号） |
| 模组（含字体/素材） | `E:\datawintest\MODS`、`E:\plain-vivid-launcher\dist\mods` |
| **KG 源码** | `E:\KuroakiGmk-src`（git clone，`--depth 1`） |
| **KG 安装版资源** | `E:\KuroakiGmk\Assets`（Notes / NoteSkinFull / Shaders / GameUI / Gimmicks …） |
| 旧的研究/对拍目录 | `E:\vividstasis-sim`（`JUDGEMENT.md` / `HANDOFF.md` / `roadmap.md`） |

### 1.2 构建

```powershell
# 关掉正在运行的构建版（否则 exe 被占用）
Get-Process -Name InfinityCreating -ErrorAction SilentlyContinue | Stop-Process -Force

# 构建（batchmode）
& 'D:\unity6000058f2\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile 'E:\vs-build.log'

# 看结果
Get-Content 'E:\vs-build.log' | Select-String 'build Succeeded|error CS'
```

> 构建 ~2 分钟。若日志出现 `another Unity instance is running`：说明有 Unity（编辑器或残留 batch）占着工程，等它退出或关掉编辑器。

### 1.3 测试（**改完必须跑**）

```powershell
& 'D:\unity6000058f2\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile 'E:\vs-tests.log'

Get-Content 'E:\infinity-creating\TestReport.txt' | Select-String 'parsed=|PROBE|checks failed'
```

**验收基线（必须全部保持）**：

```
parsed=137 parseErrors=0 compared=137 mismatches=0
PROBE APO/ENCORE: notes=3236 acrit=3236 ... score=1010000.0 perfect=True
PROBE APO/Finale: notes=959  ... perfect=True
PROBE BLOM/FINALE: notes=1565 ... perfect=True
PROBE Self/ENCORE: notes=1444 ... perfect=True
gimmick crop checks failed=0
mine checks failed=0
hold checks failed=0
offset checks failed=0
note motion mod checks failed=0
NOTE MOTION CORPUS files=53 ... failures=0
note motion corpus checks failed=0
flow checks failed=0
```

测试内容（`Assets/Editor/ChartTests.cs`）：
1. 全部 .vsc 事件数/note 数 与 `Assets/StreamingAssets/oracle.tsv`（Python 参考实现导出）对拍
2. 4 张谱的 headless 自动播放，断言全 acrit + 分数 1,010,000
3. **crop 断言**（proxy 裁切规则）
4. **mine 断言**（躲开=acrit、按住=miss）
5. **hold 断言**（全程按住=5 acrit；提前松手=2 acrit+1 good+2 miss 且 `IsComplete()`）
6. **offset 断言**（judge/visual 时间换算、晚 40ms 在 +40 时变 acrit）
7. **NoteMotion 断言**（默认值、逐轨参数、负/零滚动、boost、`_`、同刻覆盖、`.vsv`/未接 mod 告警）
8. **NoteMotion 语料扫描**（53 张目标谱的全部事件边界、BPM 点和 100ms 网格）
9. **flow 断言**（Boot→Play→整曲 autoplay→Results→Restart）

独立 GML Oracle：

```powershell
& 'D:\unity6000058f2\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.NoteMotionOracle.Export `
    -noteMotionOracleOutput 'E:\infinity-creating\TestArtifacts\note_motion_samples.tsv' `
    -logFile 'E:\vs-note-motion-oracle.log'
python tools\vsm_note_motion_oracle.py
```

### 1.4 运行与看画面

```powershell
Start-Process 'E:\infinity-creating\Build\InfinityCreating.exe' `
    -ArgumentList '-screen-width','1600','-screen-height','900','-screen-fullscreen','0'
```

- 窗口标题是 `Infinity Creating`（`productName`）
- 想看不含原版贴图的公开版外观：加参数 `-placeholder`
- 截图：本会话用的是 `computer_*` 工具；在纯命令行环境下可用 PowerShell + Win32 截图（见 §12）

---

## 2. 目录与文件职责

```
E:\infinity-creating
├─ Assets
│  ├─ Scenes\Main.unity           相机 + Game 对象（由 Editor/SetupScene 生成）
│  ├─ Scripts
│  │  ├─ Game.cs                  装配层（486 行）：相机/视图/输入/设置 → AppController
│  │  ├─ App
│  │  │  ├─ AppController.cs      状态机 Boot/SongSelect/Play/Results + 歌单/谱面/时钟（纯 C#）
│  │  │  ├─ AppState（同上文件内的 enum）
│  │  │  ├─ AudioClock.cs         音频时基（dspTime 注入），可退回手动
│  │  │  ├─ SongClock.cs          帧累加时基（测试用）
│  │  │  ├─ ITimeSource.cs        时钟接口（唯一时间源，规则 R2）
│  │  │  ├─ AppSettings.cs        TimingOffset / VisualOffset / NoteSpeed（纯数据）
│  │  │  └─ LaneKeyBindings.cs    四主轨键位默认值、保留键与交换规则
│  │  ├─ Audio\TrackPlayer.cs     music.ogg 加载（UnityWebRequestMultimedia）/暂停/重同步
│  │  ├─ Chart
│  │  │  ├─ VscChart.cs           .vsc 解析（事件流 + 警告）
│  │  │  ├─ ChartLibrary.cs       扫描目录、读 info.json、难度显示与曲绘路径
│  │  │  └─ SongQuery.cs         纯 C# 曲目搜索 / 难度过滤 / 排序
│  │  ├─ Play
│  │  │  ├─ PlaySession.cs        判定+计分（纯 C#，445 行，含 HitKind）
│  │  │  ├─ BackgroundParticleField.cs  原版背景钻尘的确定性纯 C# 模型
│  │  │  ├─ VsmTimeline.cs       VSM 区间展开、BPM 拍转毫秒与确定性轨道
│  │  │  ├─ BackgroundJacketCatalog.cs  plaudite/custom jacket 选择规则
│  │  │  ├─ NoteMotion.cs         gmlNoteModsY、7 轨快照与确定性采样
│  │  │  └─ GimmickCrop.cs        proxy 裁切规则（prcl/prcr/哨兵/负宽交换）+ GimmickTransform
│  │  └─ View
│  │     ├─ PlayfieldView.cs      对象池渲染：轨道/判定区/note/hold/bumper（396 行）
│  │     ├─ SkinProvider.cs       外部 Content 素材的唯一出口（R3）+ dev/placeholder 两套
│  │     ├─ ModernUi.cs           现代 UI 共享缩放、字体、按钮、曲绘与占位封面
│  │     ├─ MainMenuView.cs       主界面 / 继续 / 选曲 / 设置 / 退出
│  │     ├─ SettingsView.cs       分类设置页与即时应用控件
│  │     ├─ SongSelectView.cs     列表 + 详情选曲、搜索、筛选、排序
│  │     ├─ HudView.cs            游戏 HUD：四角信息框 + 判定字 + combo（287 行）
│  │     ├─ BitmapFont.cs         原版位图字体（fnt_*.png + glyphs_*.csv）逐字绘制 + 渐变
│  │     ├─ PauseView.cs          暂停面板
│  │     ├─ ResultsView.cs        结算页
│  │     ├─ HitParticles.cs       打击粒子（KG 闭式公式 + 确定性 hash）
│  │     ├─ BackgroundParticleView.cs  背景钻尘池化渲染
│  │     ├─ HitBoxLayer.cs        判定框（obj_noteIndicatorNew）
│  │     ├─ ParticleLayer.cs      IParticleLayer 接口 + Null 实现（gmk 粒子接缝）
│  │     └─ GimmickLayer.cs       IGimmickLayer 接口 + Null 实现（gmk proxy 接缝）
│  ├─ Editor
│  │  ├─ BuildScript.cs           batchmode 构建入口
│  │  ├─ SetupScene.cs            生成 Main.unity
│  │  └─ ChartTests.cs            全部自动化断言（362 行）
├─ Content
│  ├─ Play\                       外部游玩 PNG（note/hold/bumper/轨道/判定字/HUD/combo/粒子）
│  └─ Fonts\                      外部 fnt_credits / fnt_monacovs PNG+CSV
├─ Save\                          运行后生成 InfinityCreating.json
│  ├─ StreamingAssets\oracle.tsv  Python 参考实现的期望值
│  └─ Scenes
├─ Build\                         构建输出（Charts/ 子目录可放便携谱面）
├─ docs\
│  ├─ ARCHITECTURE.md             分层/硬规则/重构计划（**每个 PR 前必读**）
│  ├─ PORT-KG.md                  KuroakiGimmick 可移植性分析（P0 已完成）
│  ├─ GIMMICK.md                  .vsm/proxy/gmk 语义（31KB，最厚的参考）
│  ├─ NOTE-RENDERING.md           滚动/绘制公式
│  ├─ ROADMAP.md                  里程碑
│  ├─ ART-SPEC.md                 美术规格/导出流程
│  ├─ BUG-long-holds.md           历史 bug 记录（已修）
│  └─ HANDOFF-CODEX.md            本文件
├─ refs\shaders\                  从 原版游戏数据 导出的 shader 源码
└─ TestReport.txt
```

---

## 3. 硬性规则（来自 `docs/ARCHITECTURE.md`，违反会导致返工）

| 规则 | 内容 | 检查方法 |
|---|---|---|
| **R1** | `Play/`、`Chart/`、`App/` 是**纯 C#**，不许 `using UnityEngine` | `grep -r "using UnityEngine" Assets/Scripts/Play Assets/Scripts/Chart Assets/Scripts/App` |
| **R2** | 时间只有一个来源：`ITimeSource`（`SongClock` / `AudioClock`），其它地方不许自己累加 delta | 搜 `.deltaTime`，只应出现在 `Game.Update` 传给 `Advance/Update` 的地方 |
| **R3** | 素材只经 `SkinProvider` 从游戏根目录 `Content/` 取 | `grep -rn "Resources.Load" Assets/Scripts` 应为空 |
| **R4** | 视图只读「快照」（`HudState` / `PauseState` / `ResultsState` / `GimmickCrop`），不许访问 gameplay 状态 | 看 `View/*View.Draw(in XxxState)` 的签名 |
| **R5** | 新系统先写纯 C# 断言，再接 Unity | `ChartTests.cs` 里每类断言 |
| **移植优先** | 原版有实现的照抄；原版怪癖照抄并记录，不要"顺手修正" | `ARCHITECTURE.md` §1.0 |
| **age 特效** | 存 `BirthMs`、按 `age` 闭式求值；`ChartStarted` 必须 `Clear()`；池化渲染器要重置 color/rotation/scale | `ARCHITECTURE.md` §1.1a |

**新增系统的自检**：如果为了接一个新系统要改 **≥5 个已有文件**，说明接缝切错了（见 `ARCHITECTURE.md` §1.1）。

---

## 4. 坐标系与关键常量

### 4.1 画面

- 原版网格 **320×180**，1 世界单位 = 1 原版像素
- 正交相机：`orthographicSize = 90`，位置 `(160, 90, -10)`，黑色背景
- Unity y 向上，原版 y 向下：**`unityY = 180 - originalY`**
- 判定线：原版 `y = 144` → Unity `36`（`PlayfieldView.JudgeY = 36`）
- 顶部：`TopY = 180`

### 4.2 轨道

```csharp
LaneWidth = 23, NoteHeight = 7
XOf(lane) = lane < 4 ? 126 + 23*lane : 126 + 23*((lane-4) + 0.5)
// 键轨 0..3，bumper 4..6（L/M/R），bumper 用两侧相邻键：L=D|F  M=F|J  R=J|K
```

### 4.3 滚动

```csharp
scroll = op_note_speed / 5 + 1          // 默认 speed 1 -> 1.2
y(original) = 144 - (distance*0.1*scroll + driven*bps*22) - wave*0.2*sin(distance/152)
// distance = note.ms - now（毫秒）
WavePhasePerMs = 0.006578947368421052
```
- 默认速度下 **0.12 px/ms**（1200ms 走 144px）
- 实现在 `Play/NoteMotion.cs`；`PlayfieldView.YOf` 调用它

### 4.4 起始位置（原版 `cc_Create_0:109`）

```csharp
cpos = min(firstNoteSec - 1.5, 0) - countin      // countin = 1.5 秒
```
- 第一音符在 0ms 的谱 → 从 **-3.0s** 开始（150BPM 下 -7.5 拍）
- 第一音符在 5.026s（volcanic）→ 从 **-1.5s** 开始，前奏完整播放
- 音频用 `PlayScheduled(dsp + (-cpos))` 对齐 0 点

### 4.5 偏移（两个，符号与原版一致）

```csharp
JudgeTimeMs  = NowMs - TimingOffsetMs                      // 判定
VisualTimeMs = NowMs - TimingOffsetMs - VisualOffsetMs      // 渲染
```
- **正值 = 谱面/判定延后**（补偿音频输出延迟）
- 原版：`offset_ms = op_timing_offset*song_speed - currentms`；视觉再多吃一个 `op_visual_offset`
- `song_speed` 未实现（系数=1）；`op_gimmick_offset` 未实现
- 设置统一写入游戏根目录 `Save/InfinityCreating.json`；首次启动从旧 PlayerPrefs 迁移

### 4.6 判定窗口（`cc.timings = [35,70,110,150,200]`）

| \|Δ\| | 判定 | 分数权重 | 精度权重 |
|---|---|---|---|
| ≤35 | A.CRITICAL | 1.01 | 100 |
| ≤70 | CRIT | 1.00 | 100 |
| ≤110 | GREAT | 0.75 | 75 |
| ≤150 | GOOD | 0.50 | 50 |
| 晚 150–200 | GOOD | 0.50 | 50 |
| 早 150–200 | MISS | 0 | 0 |
| >200 未按 | MISS | 0 | 0 |

`Score = Σ权重 × (1_000_000 / NoteCount)`；全 acrit → **1,010,000**。
combo：miss 归零，good 不变，其它 +1。

---

## 5. 判定语义速查（`Play/PlaySession.cs`）

| `.vsc` type | `NoteKind` | 规则 |
|---|---|---|
| 0 | `Chip` | 5 档窗口；早 >200ms 直接 `break`（不消耗 note）；晚 150–200 算 GOOD（`early ? Miss : Good`） |
| 1 | `BumperWide` | 按下时 `distance <= 200` → **一律 A.CRITICAL**，**早按下界无限制**（原版如此） |
| 8 | `BumperChip` | 与 Chip 相同 5 档 |
| 2 | `Hold` | 见下 |
| 6 | `MineKey` | **躲避**：`lastHeld < note.ms - 35` → acrit；否则 miss |
| 7 | `MineBumper` | 同上，bumper 用相邻两键的 `max(lastHeld)` |

**共享按键仲裁**（`obj_note_rendering_Step_0`，Note Judging Fix 默认开启）：
bumper 与相邻键轨共用物理键时，先比较各轨下一 note 的时间；较早的 note 所在 lane 可以消费本次按键，
另外的竞争 lane 在该次按键中 blocked。Legacy Note Judging 默认也开启，因此同时间戳的竞争 note
不会互相 block。该规则避免一次按键误触发相邻 lane 的 note，尤其避免 timing bumper 被提前 150–200ms
误判为 MISS。

**Hold**（`NoteCount += 2 + parts`，`parts = floor(max(0, end-ms-150)/msPerBeat)`）：
- 头：`distance <= 150` → acrit（**早按下界无限制**）；晚了 → 双 miss（`add_hold()` 的怪癖）
- 身体：每拍一段；按住 → acrit；没按住超过 **200ms**（`timings[4]`）→ miss
- 尾：按住到 end → acrit；提前 ≤150ms 松 → acrit；更早 → **early GOOD**
- 松手后剩余段**继续逐个 miss**（否则谱面永远打不完——这是曾经的 bug）
- 视觉（`obj_pressed_holds_Draw_0`）：松手或漏掉头后 `held=false`，整条 Hold 永久降低为 50% 透明；
  后续重新按住只恢复判定，不会重新变亮

**HitKind**（给特效用的来源标记，`PlaySession.LastHitKind`）：
`Chip / Wide / HoldHead / HoldTick / HoldTail / Mine`，与 `LastJudge`、`LastJudgeLane` 同步更新。

---

## 6. 已完成里程碑（含验证方式）

### A1–A5：切缝（重构，行为不变）

| 步 | 内容 | 文件 |
|---|---|---|
| A1 | 时钟抽象 | `App/ITimeSource.cs`、`App/SongClock.cs` |
| A2 | 素材收口 | `View/SkinProvider.cs`（dev/placeholder） |
| A3 | HUD 抽出 | `View/HudView.cs` + `HudState` |
| A4 | 流程状态机 | `App/AppController.cs`（Boot/SongSelect/Play/Results） |
| A5 | gmk 接缝 | `Play/GimmickCrop.cs`、`View/GimmickLayer.cs`、`View/ParticleLayer.cs` |

验证：每次重构后 `parsed=137 mismatches=0` + 截图与上一版一致 + `Game.cs` 行数下降。

### M1：音频（`App/AudioClock.cs`、`Audio/TrackPlayer.cs`）

- `music.ogg` → `UnityWebRequestMultimedia` 解码 → `AudioSource`
- 时基 = `AudioSettings.dspTime`
- 加载期间**暂停时钟**（`app.SetPaused(true)`），加载完 `PlayFrom(NowMs)` + `Rebase`
- 日志探针：`drift @1s/2s/3s chart=… audio=… diff=0.0ms`
- 已知：谱面自身偏移（`chartoffset`）未接；`song_speed` 未接

### M2：可玩性闭环

- `View/PauseView.cs`：PAUSE 面板（暂停时 HUD 隐藏）
- `View/ResultsView.cs`：分数/acc/判定分布/FC·AC 徽章；所有 note 判完后，在谱面结束与 `AudioClip.length` 二者较晚的时间点自动进入
- 输入偏移（见 §4.5）+ note speed 持久化
- 独立主界面、分类设置页与列表式选曲页；暂停页退出后回到选曲
- 开发快捷键：`End` 直接跳结算

### HUD（2024 版式，照 `cc_Draw_0`）

| 元素 | 坐标（网格） | 资源 |
|---|---|---|
| 整屏框（含 PAUSE 盒） | (0,0) 320×180 | `sp_hud_overlay` |
| 分数窗 | (259,2) 61×15 | `sp_hud_score_0` |
| 分数文字 | 居中 290, y=1 | `fnt_credits`（原版位图字体） |
| 曲名 / 作曲 | (3,166)，**竖直渐变** #FF006E→#D800FF / #B200FF→#1F1FFF | `fnt_monacovs` |
| 难度条 / Level / 数字 | (274,167) / (277,170) / (300,169) | `sp_hud_diff_*` / `sp_hud_level` / `sp_hud_num_*` |
| 自动播放徽章 | (311,32) | `sp_hud_fc_2` |
| 判定字 | 中心 (160,28)，命中 1.125→1（0.5s） | `sp_judgements_2` = `judge2_1..5` |
| combo | 墨迹顶 y=6，居中 160 | `sp_combofont_<ascii>`，字模 32×32、墨迹 15×16、步进 **8**、命中上跳 3px |

**字体机制**（`View/BitmapFont.cs`）：`fnt_*.png` + `glyphs_*.csv`（`char;x;y;w;h;advance;offset`），
`GUI.DrawTextureWithTexCoords` 逐字绘制；`DrawGradient` 把每个字模切 8 条横带做渐变。

### 打击特效（照 KG `SceneRenderer.Judgment.cs`）

| 元素 | 规则 |
|---|---|
| 判定框 | 4 条 1px 边；`dx 0→15`（宽判定 `0→27`，`x2 = cx + dx`）、`dy 0→7`，1/3s outExpo；1/6s 后 1/3s 淡出 |
| 火花 | 每侧 7 颗 `sp_noteparticle`（**帧=判定档位**、45°）；`α = 1 - age*240/50`；`size = 8α`；`travel = 240*age`；`vx=(h*2-1)*0.75`、`vy=(h*2-1)*0.4` |
| 钻尘 | 每侧 4 颗 `pt_diamonddust`；`α = 0.8 - age*240/75`；`travel = 240*(0.8*age - fade*age²/2)`；`vx=h*0.5*(±0.4)`、`vy=h*0.5*(-1.3)`；帧 `(h*5)%4` |
| 宽判定 | 火花 3 簇 `cx ± 22`；钻尘 `lane 4:(0,-5,-.4)(22,-5,.4)`、`5:(0,-5,-.4)(0,5,-.4)`、`6:(0,5,-.4)(-22,5,.4)` |
| hold 身体 tick | **只有两簇钻尘**（无框、无火花） |
| mine | 只有**踩中（judge==miss）**才闪框，无粒子 |
| 被动 MISS | `handle_judgement_*` 的 indicator=true、squares=false、dust=false：**只有红框** |
| 主动早键 MISS | 按键分支仍传 indicator/squares/dust=true，因此保留粒子（原版行为） |
| 连击尘 | 每次非 MISS 判定生成 4 簇 @ y=16，`vx=±1`、`vy=±0.4`，count 2，α 0.5，白色；横向位置 `160 ± (string_width/2 + 6)` |
| 随机数 | `HitParticles.Hash(n)`（KG 的 `Timeline.Hash`），种子 `time*131 + lane*17` → **确定性、可回放** |
| 生命周期 | 全部 `Clear()` on `ChartStarted`；`age < 0` 就丢弃 |

---

## 7. 素材与参考数据

### 7.1 原版 GML（唯一权威）

```
E:\datawintest\笔记_all\CodeEntries\gml_Object_obj_note_rendering_Step_0.gml     判定/按键/自动 miss
E:\datawintest\笔记_all\CodeEntries\gml_Object_obj_note_rendering_Draw_0.gml     渲染/visual offset
E:\datawintest\笔记_all\CodeEntries\gml_Object_obj_pressed_holds_Step_0.gml      hold 身体/尾
E:\datawintest\笔记_all\CodeEntries\gml_GlobalScript_handle_judgement.gml        判定分发 + 特效 flag
E:\datawintest\笔记_all\CodeEntries\gml_Object_obj_noteIndicatorNew_*.gml        判定框
E:\datawintest\笔记_all\CodeEntries\gml_Object_cc_Create_0.gml                   起始位置/BPM/时钟
E:\datawintest\笔记_all\CodeEntries\gml_Object_cc_Draw_0.gml                     HUD 四角
E:\datawintest\笔记_all\CodeEntries\gml_Object_o_combodisplay_*.gml              combo
E:\datawintest\笔记_all\CodeEntries\gml_Object_o_judgement_ingame_*.gml          判定字
```

### 7.2 KG（C# 参考实现，**推荐先读**）

```
E:\KuroakiGmk-src\src\Graphics\Scene\SceneRenderer.Judgment.cs   打击特效（公式+常数+注释）
E:\KuroakiGmk-src\src\Graphics\Scene\SceneRenderer.Particles.cs  粒子绘制
E:\KuroakiGmk-src\src\Graphics\Scene\ProxyGeometry.cs             proxy 几何
E:\KuroakiGmk-src\src\Core\Definitions\GimmickValidation.cs       gmk 校验（532 行）
E:\KuroakiGmk-src\src\Core\Definitions\GimmickParticleEmitter.cs  gmk 粒子发射器
E:\KuroakiGmk-src\src\Core\Timing\Timeline.cs                     mod 求值 + Hash
E:\KuroakiGmk-src\src\Core\Timing\NoteMotion.cs                   滚动公式（已移植）
E:\KuroakiGmk-src\src\Core\Assets\NoteSkinProfile.cs / GameFxProfile.cs   皮肤/FX
E:\KuroakiGmk-src\src\Graphics\Text\GameUiRenderer*.cs / UiFont.cs        HUD 文本
```
详见 `docs/PORT-KG.md`（含可移植性矩阵与优先级）。

### 7.3 资源导出

- Sprite：`E:\datawintest\sprites\Sprites\sp_xxx_0.png`（按帧号命名，可直接 copy 到根目录 `Content/Play`）
- 字体：`E:\datawintest\MODS\Custom Songs Mod v3.3.5\fonts\fnt_*.png` + `glyphs_fnt_*.csv`
- 素材目录：游戏根目录 `Content/Play/`、`Content/Fonts/`
  - 运行时直接读取 PNG/CSV，不进入 Unity Resources
  - 构建脚本将 `Content/` 原样复制到 `Build/Content/`

---

## 8. 输入与操作

| 键 | 作用 |
|---|---|
| `D F J K` | 四条主轨默认键；可在设置 → 键位修改 |
| bumper | 不占额外键：L=D\|F，M=F\|J，R=J\|K |
| `Space` / `Esc` | 暂停 / 继续 |
| 暂停页：`R` | 重开 |
| 暂停页：`Q` | 退出对局 → 选曲页 |
| 选曲页：`↑` `↓` | 切换曲目 |
| 选曲页：`←` `→` | 切换难度 |
| 选曲页：`/` | 聚焦搜索 |
| 选曲页：`S` / `F` | 切换排序 / 循环难度筛选 |
| 选曲页：`F2` | 打开设置 |
| 选曲页：`F5` | 手动重扫曲库、元数据、音频与曲绘 |
| 选曲页：`Enter` | 开始游玩 |
| 界面：`Tab` / `↑` `↓` / `←` `→` / `Enter` / `Esc` | 切换栏位 / 选择与调整 / 确认 / 返回 |
| `End` | 开发用：直接跳结算 |

---

## 9. 已知问题 / 技术债

1. **`Game.cs` 约 700 行**：装配 + 多个 `BuildXxx()` 状态构造 + 设置持久化 + 特效发射。超过 `ARCHITECTURE.md` 的预期，建议拆 `View/ScreenBinder.cs` 和设置存储层。
2. **bloom 缺失**：原版粒子/判定框/判定字经过 `sh_bloom`（`intensity = 5`），我们没有任何后期，所以"发光感"差一截。KG 里有 `NativeGimmickRenderer.Shaders.cs` 可参考参数。
3. **通用 NoteMotion、背景粒子、`.vsp/img*` 与基础 proxy 已完成**：图片和全局图层已接入，legacy proxy 支持基础裁切/仿射/alpha；波形/斜切/投影、透明背景和完整 UI/粒子捕获仍待接。
4. **外部素材是可选的 Auto 模式**：无 `Content` 时使用程序化素材；把 `Content/Play` 和 `Content/Fonts` 放在 exe 同级后，重启会自动加载。
6. **`song_speed` / `chartoffset` / `op_gimmick_offset` 未实现**：偏移都按 1 倍处理。
7. **`.vsv` 未实现**：当前语料没有 `.vsv`；发现文件时使用原版空列表的恒等距离映射并记录兼容告警。不要混淆 `.vsv warpedTime` 与 `.vsm velocity`。
8. **VSM 全量演出未实现**：基础 note motion 已接；视觉代理、粒子和其余 note 特效仍未闭环。

---

## 10. 下一步任务（按优先级）

| # | 任务 | 涉及文件 | 验收 |
|---|---|---|---|
| 1 | **视觉抽样** | `looping/ENCORE`、`linedelta/ENCORE` 等代表谱 | VSP 图层、图片变换与 note/HUD 同帧对拍 |
| 2 | **legacy proxy 渲染** | 实现 `IGimmickLayer` 与 RenderTexture 合成 | `prcl/prcr`、透明背景和 UI/粒子层级正确 |
| 3 | **`imgskew*`** | 独立图片已具备取样与诊断；渲染需要自定义网格或材质 | 倾斜图与 GML Oracle 对齐 |
| 4 | **gmk 数据模型（P1）** | 新 `Gimmick/`：搬 Definition/Validation/ParticleEmitter | 实际 GMK JSON 全解析、诊断完整 |
| 5 | **gmk 渲染** | Unity 版背景、mask、jacket、proxy、粒子阶段 | 常见 native/custom gmk 对拍 |
| 6 | **bloom 与皮肤** | 新 bloom 层 + `NoteSkinProfile` | 光晕和 stopmotion/extendnova/stargazers 可用 |
| 7 | **切割 `Game.cs`** | 拆 `ScreenBinder` | 装配与持久化移出 |

**Beta 0.0.1 产物**：`Release/InfinityCreating-beta0.0.1-win64.zip`，SHA256
`22ff990750b2c9ba31059e8f8e9cc4caffa507af135bf34ae6b9dad3b2058d1a`。

---

## 11. 建议的第一批命令（新会话开箱）

```powershell
# 0) 检查版本库
cd E:\infinity-creating
git status --short --branch

# 1) 确认基线
& 'D:\unity6000058f2\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile 'E:\vs-tests.log'
Get-Content TestReport.txt | Select-String 'parsed=|checks failed'

# 2) 构建并跑起来
& 'D:\unity6000058f2\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile 'E:\vs-build.log'
Start-Process 'E:\infinity-creating\Build\InfinityCreating.exe' `
    -ArgumentList '-screen-width','1600','-screen-height','900','-screen-fullscreen','0'
```

---

## 12. 调试技巧与常见坑

### 12.1 看日志

```
%USERPROFILE%\AppData\LocalLow\InfinityCreating\Infinity Creating\Player.log
```
日志前缀统一是 `[Infinity/Creating]`。有用的行：

```
[Infinity/Creating] charts root = … songs = 110 skin = Dev
[Infinity/Creating] APO/ENCORE.vsc events=2543 noteCount=3236 first=0ms start=-3000ms warnings=0
[Infinity/Creating] audio APO 208.2s start=-3000ms
[Infinity/Creating] drift @1s chart=… audio=… diff=0.0ms playing=True
```

### 12.2 常见坑（都踩过）

| 坑 | 现象 | 对策 |
|---|---|---|
| **PowerShell 改 .cs 会毁中文** | 编译报 `CS1010 Newline in constant` | 只用 `edit`/`write` 工具改 `.cs`；批处理用 python 脚本文件（不是 `python -c`） |
| Unity 工程被占用 | `another Unity instance is running` | 关掉编辑器/等 batch 退出；`Temp/UnityLockfile` 可删 |
| 构建版 exe 被占用 | 构建失败或 exe 时间戳不变 | 先 `Stop-Process -Name InfinityCreating` |
| 改了样式但画面没变 | 旧实例/构建副本还在 | 确认只有一个进程；编辑根目录 `Content/`，重新构建后检查 `Build/Content/` |
| 存档没有更新 | 运行的是另一份构建 | 检查与当前 exe 同级的 `Save/InfinityCreating.json` |
| 时间轴回跳 | 粒子变巨大/重播/串色 | 见 `ARCHITECTURE.md` §1.1a：`ChartStarted` 清特效 + `age<0` 守卫 + 重置 color |
| 单位混用 | 元素位置偏几十像素 | HUD 统一用 `Rect Grid(x,y,w,h)`（网格→屏幕），别把网格数当像素 |
| 字幕/日志中文乱码 | 只是控制台编码 | 用 `read` 工具看文件，别信 PowerShell 输出 |

### 12.3 截图对拍


---

## 13. 文档阅读顺序

1. **本文件**（全景 + 状态）
2. `docs/ARCHITECTURE.md`（规则，改代码前必读）
3. `docs/PORT-KG.md`（KG 能给我们什么，P0 已完成）
4. `docs/GIMMICK.md`（`.vsm`/proxy/gmk 语义，31KB，做 gmk 时精读）
5. `docs/NOTE-RENDERING.md`（滚动公式）
6. `docs/ROADMAP.md`（里程碑）
7. `E:\vividstasis-sim\JUDGEMENT.md`（早期判定研究结论，含 GML 行号）

---

## 14. 关键代码速查

### 14.1 `AppController`（流程与时钟）

```csharp
var app = new App.AppController(chartsRoot, clock) { Log = Debug.Log };
app.ChartStarted += OnChartStarted;      // 新谱面：清特效、加载音频
app.Autoplay = true;
app.Boot("APO", "ENCORE");               // -> StartPlay()
app.Update(deltaMs, held, pressed);      // 推进时钟 + 判定（内部用 JudgeTimeMs）
app.TogglePause() / app.Restart() / app.NextSong(±1) / app.NextDiff(±1)
app.VisualTimeMs                         // 渲染用时间
app.LastJudge / app.LastJudgeAt / app.Session.LastHitKind / app.Session.LastJudgeLane
```

### 14.2 `PlaySession`（纯 C#，可单测）

```csharp
var s = new Play.PlaySession { Autoplay = false };
s.Build(chart, bpmDisplay * 2);          // 事件按时间/BPM 排序，构造 7 条轨道
s.Update(nowMs, held[4], pressed[4]);
s.Score / s.Accuracy / s.Combo / s.MaxCombo / s.Acrit / s.Crit / s.Great / s.Good / s.Miss
s.NoteCount / s.IsComplete()
```

### 14.3 视图

```csharp
view.Init(transform, skin);              // 建对象池
view.SetChart(session);                  // 换谱面
view.Render(nowMs); view.EndFrame();     // 每帧
view.SetVisible(bool);                   // 非 Play 状态隐藏
view.LaneX(lane);                        // 特效发射点
view.HitBoxes.Emit(x, y, judge, wide, t);
view.HitFx.EmitHit(x, y, judge, wide, lane, t);
view.HitFx.EmitHoldTick(x, y, judge, t, lane);
view.HitFx.EmitComboDust(halfWidth, t);
view.HitFx.Clear(); view.HitBoxes.Clear();
```

### 14.4 HUD

```csharp
hud.Skin = skin;
hud.Draw(HudState s);      // 内部 DrawChrome（四角）+ DrawJudgement（判定/combo）
```

---

## 15. 术语表

| 词 | 含义 |
|---|---|
| VS | Vivid Stasis，原版游戏 |
| `.vsc` | 谱面文件（note + BPM） |
| `.vsm` | mod 文件（SV/gimmick/offset 等） |
| gmk / CGMK | Custom Gimmicks 模组，用 `.vsp` + `img*/pr*` 做画面效果 |
| KG | KuroakiGimmick，C# 写的 VS 编辑器/预览器（我们的参考实现） |
| proxy | 原版把已渲染画面切片再变换绘制的机制 |
| acrit | A.CRITICAL（最高判定） |
| bumper | 三条宽判定轨（L/M/R），用相邻两键触发 |
| hold / mine | 长条 / 地雷（躲避判定） |
| base/anchor | 谱面文件的坐标基准（本项目统一用 320×180 网格） |
