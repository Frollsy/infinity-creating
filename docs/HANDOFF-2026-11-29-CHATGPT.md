# 交接：Infinity/Creating 1.1.0（接手开发版）

日期：2026-11-29
仓库：<https://github.com/Frollsy/infinity-creating.git>（`main`，HEAD `6d503c0`；本文与提示词是新增、未提交）
对象：下一个接手这个项目的模型 / 人

这份文档只写「接手必须知道的事」。完整功能清单看 [RELEASE-README.md](../RELEASE-README.md)，
分层原则看 [ARCHITECTURE.md](ARCHITECTURE.md)，gmk 逐字段语义看 [GIMMICK.md](GIMMICK.md)，
cmpf 语言本身看参考模组的 `documents/自定义mpf脚本说明.md`。

---

## 1. 一页速览

| 项 | 值 |
| --- | --- |
| 项目 | **Infinity/Creating** —— Vivid Stasis 自定义谱的 Unity 播放器/模拟器，不是重写游戏 |
| 工作目录 | `E:\infinity-creating` |
| 引擎 | Unity **6000.3.28f1**，编辑器 `D:\unities\editors\63LTS\Editor\Unity.exe` |
| 版本 | **1.1.0**（`App/BuildInfo.cs`；`ProjectSettings.asset` 的 `bundleVersion` 同步） |
| 当前状态 | 可玩、可发版；三套诊断全绿；最后一次真实谱面回归通过 |
| 发行包 | `Build/InfinityCreating-1.1.0-win64.zip`，33,314,902 B，SHA256 `44447af245f4e244d0e9014945569410fa24d8ed5843bd1fc0adec211544f19d`（`Build/` 不入库） |
| 谱面语料 | `D:\Steam\steamapps\common\vividstasis\Custom Songs`（30+ 曲包） |
| 参考实现 | `E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2`：GML 源码在 `codes/`，文档在 `documents/` |
| 测试谱 | `...\Custom Songs\Self`（允许随意改 `.vsm`，测完恢复） |

一句话：**谱面解析、判定计分、音频时钟、GMK 演出、VSP 图片/文本、legacy proxy、自定义 MPF 脚本都已接通；
剩下的工作主要是「和原版逐条对齐」而不是「从零补功能」。**

---

## 2. 先跑一遍，建立基线

```powershell
$U = 'D:\unities\editors\63LTS\Editor\Unity.exe'
$P = 'E:\infinity-creating'

# 1) 纯编译（必须先跑，见下方「坑」）
& $U -batchmode -quit -projectPath $P -logFile "$P\TestArtifacts\compile.log"

# 2) 三套诊断
& $U -batchmode -quit -projectPath $P -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile "$P\TestArtifacts\charttests.log"
& $U -batchmode -quit -projectPath $P -executeMethod InfinityCreating.EditorTools.CmpfDiagnostics.Run -logFile "$P\TestArtifacts\cmpf.log"
& $U -batchmode -quit -projectPath $P -executeMethod InfinityCreating.EditorTools.ModStoreDiagnostics.Run -logFile "$P\TestArtifacts\modstore.log"
```

预期基线（2026-11-29）：

- 编译 `error CS` 数量 = 0。
- `ChartTests`：54 组断言，`failed=0`；`.vsc` 对拍 `parseErrors=0 mismatches=0`（交接时 `parsed=137`，会随语料增减）；
  自动播放 `perfect=True score=1010000`。
- `CmpfDiagnostics`：
  `CMPF PASS lexer/arith/strings/flow/arrays/structs/shortcircuit/meta/sections/builtins/errors/host/scheduler/debug/callbacks/input/recolor/skin/runner/keymap/permissions=PASS`。
- `ModStoreDiagnostics`：PASS。

实机截图（不需要交互，跑完自己退出）。**先出开发构建**：`Build/InfinityCreating.exe` 不一定是新的，
发版脚本 `ReleaseBuildScript.BuildRelease` 只产 zip、不更新这个 exe。

```powershell
& $U -batchmode -quit -projectPath $P -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile "$P\TestArtifacts\build.log"

& "$P\Build\InfinityCreating.exe" -autostart -song APO -difficulty ENCORE `
  -captureAt 4000 -capturePath "$P\TestArtifacts\shot.png" -logFile "$P\TestArtifacts\run.log"
```

`-song` 用曲包文件夹名，`-difficulty` 用难度名（`NORMAL`/`HARD`/`ENCORE` 等）。
其它开关：`-placeholder`（强制内置占位皮肤）、`-no-proxy-postprocess`、`-no-proxy-trapezoid`。

### 三个必踩的坑

1. **`-executeMethod` 可能跑在上一版程序集上**（同一进程里先编译后执行，但有时加载的是磁盘上的旧 dll）。
   所以先跑一次纯编译，或者同一条诊断命令连跑两次比对结果。这个坑在本项目里浪费过好几次时间。
2. **PowerShell 把 UTF-8 的 .md / .cs 当 GBK 读**。看文件用编辑器/`read` 工具；
   写提交信息用 `[System.IO.File]::WriteAllText($p, $text, (New-Object System.Text.UTF8Encoding($false)))` 再 `git commit -F`，
   否则 PowerShell 的 `Set-Content -Encoding utf8` 会加 BOM。
3. **`Build/InfinityCreating.exe` 可能是旧构建**（发版只写 zip）。要跑实机先执行 `BuildScript.Build`，
   或者直接从 `Build/InfinityCreating-<版本>-win64.zip` 解压到 `TestArtifacts/` 里跑。

---

## 3. 代码结构

```
Assets/
  Scripts/
    App/         状态机、时钟、设置、存档、命令行、cmpf 键码映射
    Chart/       纯 C# 解析：.vsc / .vsm / .vsp / 文本 / 曲库
    Play/        纯 C# 玩法逻辑：判定、滚动、mod 值存储、cmpf 运行时、各 gimmick 状态机
      Cmpf/      cmpf 语言与宿主（11 个文件，见 4.4）
    View/        Unity 渲染层：轨道、note、gmk 图层、proxy 合成、HUD、各页面
    Game.cs      装配：相机 / 输入 / 渲染调用 / OnGUI / 日志
  Editor/        诊断与构建脚本（ChartTests、CmpfDiagnostics、ReleaseBuildScript…）
  Shaders/       VspSprite（VSP 斜切）、FxFilm、Chroma 等
  Scenes/Main.unity
Build/           构建产物（gitignore）
Content/         本地素材，**永远不提交**（版权）
docs/            设计/交接文档
```

关键文件与体量（行数按 2026-11-29 统计）：

| 文件 | 行数 | 职责 |
| --- | --- | --- |
| `Game.cs` | 1483 | 上帝对象：相机、输入、谱面根、cmpf 日志/消息、渲染调用、OnGUI。**债务集中点** |
| `View/SkinProvider.cs` | 1187 | 素材唯一入口，`Content/` 外部加载 + 占位回退 |
| `View/ProxyCompositeView.cs` | 1026 | 房间捕获、proxy 裁切/变换/蒙版/sine/梯形、滤镜、合成 |
| `Play/Cmpf/CmpfParser.cs` | 1067 | 词法后递归下降 + 31 opcode 字节码生成 |
| `Chart/VsmTimeline.cs` | 819 | `.vsm` 解析、BPM 正反查、确定性 mod 轨道 |
| `App/AppController.cs` | 804 | 状态机（MainMenu/SongSelect/Play/Results）、歌单、每帧顺序 |
| `View/PlayfieldView.cs` | 722 | 轨道/判定区/note/hold/bumper 绘制（素材+布局+绘制混在一起） |
| `Play/PlaySession.cs` | 647 | 判定 + 计分（纯 C#） |
| `Play/Cmpf/CmpfScriptHost.cs` | 545 | 55 个白名单函数、权限、回调、日志 |
| `Play/Cmpf/CmpfVm.cs` | 417 | 栈式 VM、函数表、权限门控 |
| `Play/Cmpf/CmpfRunner.cs` | 235 | `::Init::/::Main::/::Finish::` 区间调度与错误停用 |
| `Play/ModValueStore.cs` | 173 | 「脚本 → 时间轴 → 默认值」读取链 |
| `Play/ModDefaults.cs` | 179 | 标准 gimmick 出厂默认值 + 车道族默认 |

### 分层红线（ARCHITECTURE.md 的 R1–R5，仍然有效）

1. 逻辑层不许 `using UnityEngine`：`Chart/` 全部干净，`Play/Cmpf/` 11 个文件也全部是纯 C#。
   现存例外是几个 gimmick 状态机（`GimmickChecker`、`GimmickColorise`、`GimmickHue`、`GimmickProjection`、
   `GimmickRecolor`、`ProxyPostProcessSettings`、`SlashGimmick`、`StarGimmick`）因为用 `Color`/`Mathf`/`Vector2` 而引入了 Unity——
   这是既有债务，**不要再扩大**，新写的逻辑能纯则纯。
2. 时间只来自 `ITimeSource`；`Time.deltaTime` 只允许出现在时钟实现内部。
3. 素材只经 `SkinProvider` 从根目录 `Content/` 读，禁止 `Resources.Load`。
4. 渲染只读快照，不改游戏状态。
5. 新系统先写纯 C# 断言（加进 `ChartTests` 或对应的 `*Diagnostics`）。

---

## 4. 核心机制（改之前必须理解）

### 4.1 唯一时间源与每帧顺序

`AudioClock` 用 `AudioSettings.dspTime` 当唯一时基（`SongClock` 是手动回退）。
所有采样器读**视觉时间** `VisualTimeMs`（扣除判定偏移与视觉偏移），因为时间轴就是按这个时间采的。

`AppController.Update` 的顺序**不能改**（`AppController.cs:495–510`）：

```
clock.Advance(deltaMs)
Mods.Refresh(Vsm, previousVisualMs, currentVisualMs)   // 时间轴夺回自己正在写的键
CmpfHost.Update(currentVisualMs)                       // 脚本补间 / 计划写入 / 回调队列
CmpfScripts.Update(Vsm, currentVisualMs)               // ::Init:: / ::Main:: / ::Finish::
```

脚本必须是当帧最后写入者，否则「脚本盖住 gimmick」的语义就失效了。

### 4.2 ModValueStore：脚本与时间轴共存的规则

键是 `(name, proxy)`，`GlobalProxy = -1`。原工程把 gimmick 当纯函数 `timeline.ValueAt(...)`，
现在统一走 `ModRead.At(store, timeline, name, timeMs, fallback)`：

- **读**：store 命中 → 时间轴轨道 → 出厂默认（VSP 图像/文本轨道、`ModDefaults`）。
- **刷新（R3）**：时间轴这一帧仍在写某个键时，用时间轴值覆盖 store。判定是
  `active(now) || active(prev) || startedBetween(prev, now)`；第二条是关键——补间收尾那帧已经 `!active`，
  只有靠「上一帧还 active」才能把终点值带进 store。
- **持久（R5）**：写过一次没人再写就一直是那个值，`::Init::` 里的一次性写入靠这条生效。
- **清空**：跳转（`jumpto_beat`/`jumpto_s`）和换谱都 `Mods.Clear()`。原版 `cc.mod_*` 跳转后保留旧值，
  这是**唯一一处主动偏离**，别再「修回去」。

### 4.3 渲染管线

gameplay 相机 → 1280×720 `RenderTexture` 捕获 → `ProxyCompositeView` 做 proxy 裁切/平移/缩放/旋转/蒙版/
sine/梯形投影/房间滤镜 → 最终合成 → 世界空间 HUD 图层。

- 逻辑网格 **320×180**，1 世界单位 = 1 原版像素，判定线 `y = 144`（Unity 36）。
- gmk / VSP 图片 / HUD 共用 `View/RenderPriority` 排序。
- 代理房间**固定 1280×720**；原版 `set_resolution` 一类画布倍率**明确不提供**（用户要求删掉的，别加回来）。

### 4.4 cmpf 运行时

文件与职责：

| 文件 | 职责 |
| --- | --- |
| `CmpfLexer.cs` | 词法（对齐 `custom_mpf_lexer.gml`） |
| `CmpfParser.cs` | 语法 + 字节码；31 个 opcode 与 `MPF_OP_*` **编号一致**（`PushConst=0` … `Halt=30`） |
| `CmpfVm.cs` | 栈式 VM、`CmpfFunctionTable`、`CmpfRisk` 权限 |
| `CmpfValue.cs` | number/string/array/struct/undefined、运算符语义、`CmpfException` |
| `CmpfBuiltins.cs` | 27 个纯函数（数学/字符串/数组/结构/随机/缓动） |
| `CmpfScriptHost.cs` | 28 个游戏侧函数 + 权限 + 回调队列 + 日志 sink |
| `CmpfScheduler.cs` | `tween_mod_val`、`set_mod_val_at`、延迟回调的计划表 |
| `CmpfRunner.cs` | 区间调度、脚本停用、错误记录 |
| `CmpfScriptLibrary.cs` | `cmpf/` 扫描、`[难度].[名字].vsmpf`、`GLOBAL` 兜底 |
| `CmpfMessages.cs` | `short_msg` 队列（4 条、3 秒） |
| `CmpfGameAccess.cs` | `ICmpfInput` / `ICmpfGameVars` / `ICmpfJudge` 宿主接口 |

调度：`.vsm` 的 `mpf` 行是 `起始拍,结束拍,脚本名`；进入区间跑一次 `::Init::`，区间内每帧 `::Main::`，
离开那一帧 `::Finish::`。块标记独占一行：`::Init::` / `::Main::` / `::Finish::` / `::MetaData::`（`::Main::` 必须存在）。

元数据：`#RISK_LEVEL`（`SAFE` 默认 / `RISK` / `HIGH_RISK` / `CRITICAL_RISK`）、
`#MAX_LOOP_TIMES`（默认 65536，按每层循环计）、`#REFRESH_ON_EACH_RUN`（默认 true）。

权限：`add_judge_cnt`、`set_judge_timing`、`reset_judge_timing` 需 `HIGH_RISK`；
`get_game_var_global`、`get_game_var_instance` 需 `RISK`；`register_mod` 只能在 `::Init::`。不够抛 `PermissionError`。

回调：`call_callback_mod(_at)` 的名字必须是 22 个文档回调型 gimmick 之一
（`recolor`、`jumpto_beat`、`jumpto_s`、`playspeed`、`changeskin`、`df_sideline2`、`angelstar_checker_set`、
`unraveling_sidething`、`astellion_sidething`、`apocalypse_sidething`、`slash_anycol`、`slash_anycol_new`、
`lr_slash`、`plaudite_pburst`、`lr_sides_blue`、`lr_sides_red`、`lr_sides_rev_blue`、`lr_sides_rev_red`、
`sc_firework`、`sc_firework_color`、`sg_endblip`、`sg_endblip_destroy`），
或脚本 `register_mod` 过的、或谱面确实写过的轨道。统一由 `Game.RouteCmpfTrigger(trigger)` 按 `(名字, 阶段)` 分派；
只有「开始型」gimmick 把 End 阶段当空操作消费，避免误报「没有处理器」。

输入：`input_keyboard_check_key(状态, 键码)` 用 GameMaker 键码（`vk_shift` 16、`ord("M")` 77、方向键 37..40），
`CmpfKeyMap` 翻译成 Unity `KeyCode`；状态 0 按下、1 抬起、2 按住。小写字母 97..105 与数字小键盘冲突，故意不映射。

日志：`write_log` → `log_mpf.[谱面].[难度].log`；脚本错误 → `mpfruntime.[谱面].[难度].log`，
屏幕弹 `script [名字]: [类型] at line N.`，控制台另有 `[Infinity/Creating] cmpf script …`。
错误类型：`SyntaxError`、`NameError`、`TypeError`、`ZeroDivisionError`、`IndexError`、`MaxLoopReached`、
`PermissionError`、`ValueError`、`UnknownError`。

### 4.5 判定与计分

5 档窗口默认 35/70/110/150/200 ms（会话级可变，`PlaySession.judgeWindows`，`set_judge_timing` 改这里）；
hold 分头/片段/尾；bumper 三套（normal / timing / mine）；combo 规则：`good` 不加 combo，miss 归零（或回补）。
自动播放应得 `1,010,000`、combo = noteCount，这是长期基线。

---

## 5. 已实现功能（摘要）

| 领域 | 状态 | 备注 |
| --- | --- | --- |
| `.vsc` 解析 | ✅ | 与 Python 参考实现对拍 137/137 一致（基线，谱数会随语料增长） |
| 判定/计分/HUD | ✅ | 自动播放全 acrit，1,010,000 |
| 音频时钟 | ✅ | dspTime 时基，`PlayScheduled` 对齐 0 点 |
| note motion mods | ✅ | 滚动、xoffset/yoffset、beat、noterot、notealp、freeze、drawuntil、boost、wave、driven |
| 背景粒子 | ✅ | `particlexpower`/`particleypower`/`pburst*` |
| `.vsp` 图片 | ✅ | 静态/条带/变换/颜色/alpha/帧索引，含 `imgskewx_`/`imgskewy_` 剪切 shader |
| 文本层 | ✅ | 按 ID 与旧版两套，位置/旋转/颜色/alpha/缩放/间距/宽度/对齐 |
| legacy proxy | ✅ | 捕获、裁切、平移、缩放、旋转、alpha、mask/feather、sine、梯形、合成、后处理 |
| 主画面滤镜 | ✅ | gray/barrel/distort/fish/vig/bloom/ab/glitch/noise/twirl/zoom/film/chroma/underwater/posterize/hue/colorise/glow |
| GMK 全局图层 | ✅ | 与 VSP/HUD 共用 `RenderPriority` |
| 皮肤 | ✅ | `changeskin` 0..3（受 `ENABLE_SKIN_CHANGE` 门控）+ Allison 覆盖层（部分） |
| cmpf | ✅ | 语言、宿主、回调、权限、日志、输入、键码映射 |
| gimmick 值存储 | ✅ | 全部采样器迁到 `ModRead`；直接查时间轴只剩两处，都是故意的：`GimmickChecker.ShouldRefresh`（事件触发语义）和 `BackgroundParticleField` 读 `pburstspeed` 在 `burst.StartMs` 的历史值 |
| 菜单/选曲/设置/结算/暂停 | ✅ | 列表选曲、搜索、排序、键位、FPS/VSync、存档 |

逐字段 GMK 清单见 [RELEASE-README.md](../RELEASE-README.md) 的「当前可用的 GMK」表，不要在这里重抄。

---

## 6. 约定与红线

### 工作约定（来自 `IC-AGENTS.md`，仍然生效）

- 构建产物放 `E:\infinity-creating\Build`；**不要**把测试截图/报告留在 `Build`，做完清理。
- 只有用户明确要发版时才出 zip；平时只要 exe。
- 交接文档只在用户要求开新对话时写（本次就是）。
- 优先用 computer-use 做实机验证，不行再用程序截图。
- 尽量只做 `obj_custom_gimmick` 的 gimmick；其它对象的效果非必要不做。
- gimmick 效果严格参照 `Custom Gimmicks v1.14.2\documents\Custom Gimmick说明.md`。
- 「是移植，不是重写」：函数/对象命名对齐原版，常量/边界照抄；想「顺手修正」之前先确认原版行为并记录。

### 工程约定

- 代码里只用 `InfinityCreating`（标识符），给人看的地方用 `Infinity/Creating`；日志前缀 `[Infinity/Creating]`。
- **`Content/` 永远不提交**（版权）；`.gitignore` 逐个锁死了新增贴图。发行包不带原版素材。
- `!` 开头的 **mod 名字段**是「注释掉这一行」的约定，别改这个约定；`!obj:` / `!proxies:` 是真正的指令，两者不要混。
  目前消费端还有泄漏（见 §7 第 1 条），那是待办，不是规则。
- 提交：没被要求就不要 commit/push；要提交就按层次拆小（feat / test / docs），一次一个主题。
- 提交信息用文件 + `git commit -F`，避免 PowerShell 的引号与 BOM 问题。

### 改动的验收门槛

1. 编译 0 error；2. `ChartTests` 54 组 `failed=0`；3. 相关诊断 PASS；
4. 实机截图或数值对拍有依据；5. 没有新增 `Time.deltaTime` / `Resources.Load` / 逻辑层 Unity 依赖。

---

## 7. 已知限制

### cmpf 与原版的语义差异（已确认，按影响排序）

1. **`!` 注释行会从旁路泄漏**：vsm 7 字段行的 **mod 名字段**以 `!` 开头，是谱师/用户「注释掉这一行」的约定
   （原版 VSM 只识别 `!obj`、`!proxies` 两种指令，其余 `!{name}:{content}` 一律无意义）。
   我们的解析器仍会把 `!changeskin` 建成名为 `!changeskin` 的轨道，于是 `GimmickEndBlip.Latest()` 额外查
   `"!" + name`、`NoteSkinView` 用 `TrimStart('!')` 收集 `changeskin` —— 被注释掉的行在这两处仍然生效。
2. 全局变量只覆盖 7 个：`op_autoplay`、`gamefps`、`name`、`rscore`、`money`、`highest_class`、`battery`
   （后三个恒 0，`battery` 恒 100，没有档案系统）；实例变量只有 `cc.song_speed`、`cc.currentbeataccurate`。
3. `add_judge_cnt` 会同步计数/准确率/combo，但不更新原版的 x_accuracy 与 pace 显示。
4. 脚本报错后的提示是**顶部居中黑条**，原版是 `o_small_gmk_msg_dialog` 右上角动画对话框。
5. **缺失脚本文件只写日志、不弹提示**。
6. 非法元数据（如 `#RISK_LEVEL` 写了未知值）会抛 `ValueError`，原版是非 strict 降级。
7. `array_insert` 越界是**钳制**而不是抛 `IndexError`；`array_push` / `array_sort` 返回值与原版不同；
   `struct_get_names` 参数个数、`set_judge_timing` 越界处理也有差异。
8. `register_mod` 注册出来的 mod **不能被 `.vsm` 行驱动**（只在脚本内可见）。
9. 内置 mpf 动作（`quake`/`spin3D`/`wiggle`/`swirl`）与同名脚本**会同时运行**，原版行为未核对。
10. 错误类型集合已对齐，但 `mpfDebugState` / `mpfListScripts` / `mpfGetMeta` / `mpfLookupClosure`
    这些调试入口没有移植。

### 未实现 / 部分实现

- `.vsv` 变速仍是恒等映射 + 告警。
- 代理房间固定 1280×720，不提供 `set_resolution` 式画布倍率（用户明确删除）。
- `chorus_greenleft_overlay` 只做轨道覆盖层与绿色调，没有完整 Allison 皮肤集。
- RAM / 00 专用 GUI（`imga1..7` 等）依赖缺图，缺图时按占位或跳过。
- 部分原版专用对象与图层顺序存在差异；未列出的 GMK 不在兼容范围。

### 环境与素材

- 发行包用内置图形 + 系统字体；原版贴图/字体要从本地 `Content/` 提供。
- 缺 `sp_sg_endblip_0.png` 时闭幕后收拢不完整（但能铺黑与清除）。
- `fx_chroma_distort` 写 0 会发黑（原版如此）；`NEW_PRTRX_CALCULATION` 等配置开关影响 proxy 透视计算。

### 架构债

- `Game.cs` 1483 行，管 6 件事；`PlayfieldView` 同时管素材、布局、绘制。加功能前先想清楚放哪，别继续往 `Game.cs` 堆。
- 渲染链上任何一步改顺序都会影响大量谱面，改动要有截图/数值证据。

---

## 8. 后续待办（建议顺序）

### P0：正确性小修，风险低、收益高

| # | 任务 | 入口 | 验收 |
| --- | --- | --- | --- |
| 1 | 修 `!` 注释行泄漏：解析时把 mod 名字段以 `!` 开头的行直接跳过（**只处理 mod 名字段**，`!obj`/`!proxies` 指令保留），再删掉消费端特判 | `Chart/VsmTimeline.cs`、`Play/GimmickEndBlip.cs`、`View/NoteSkinView.cs` | 被注释的 `!changeskin`、`!sg_endblip` 不再生效；`!proxies`/`!obj` 行为不变；加 `ChartTests` 断言 |
| 2 | 对齐 `array_insert`（越界抛 `IndexError`）、`array_push`/`array_sort` 返回值、`struct_get_names` 元数、`set_judge_timing` 边界 | `Play/Cmpf/CmpfBuiltins.cs`、`CmpfScriptHost.cs`；对照 `codes/gml_GlobalScript_mpf_white_list_funcs.gml` | `CmpfDiagnostics` 增加对应用例 |
| 3 | 错误提示对齐原版（右上角对话框）与「缺失脚本」提示 | `Game.cs` 的 `DrawCmpfMessages`、`CmpfRunner.RecordError`、`CmpfScriptLibrary` | 实机截图；不改日志格式 |
| 4 | 新增语料静态扫描诊断：遍历 `Custom Songs/**/cmpf/**.vsmpf`，只做词法/解析/权限检查、不执行 | 新 `Assets/Editor/CmpfCorpusScan.cs` | 输出「解析失败清单 + 行号」，便于无实机发现语法缺口 |

### P1：语义对齐（需要对着 GML 逐条 diff）

| # | 任务 | 入口 |
| --- | --- | --- |
| 5 | 补全 `get_game_var_global` / `get_game_var_instance` 的名称分支，未实现的返回中性值并记录 | `CmpfScriptHost.cs` + `AppController` 的 `ICmpfGameVars` 实现 |
| 6 | 非法元数据改为降级 + 告警（对齐非 strict 解析） | `CmpfParser.cs` 的 meta 解析 |
| 7 | 核对 `register_mod` 注册名与 `.vsm` 轨道的关系：先读 `custom_mpf_registry.gml` 确认原版语义，再决定是否实现互认 | `CmpfScriptHost.cs`、`VsmTimeline.cs` |
| 8 | 核对内置 mpf 动作与同名脚本并存的语义 | `Play/GimmickMpf.cs`、`CmpfRunner` |

### P2：补全与回归

| # | 任务 | 说明 |
| --- | --- | --- |
| 9 | `chorus_greenleft_overlay` 完整皮肤集 | 需要 `Content/Play/NoteSkins/` 素材 |
| 10 | `.vsv` 实装 | 先扫语料确认有多少谱面真的用到，再决定优先级 |
| 11 | RAM / 00 专用 GUI 缺图补齐 | 低优先，缺图时占位可接受 |
| 12 | 更多真实谱面回归基线 | 目前验证过 `satrun`、`blastprocessing_davidjiang`；再挑 2–3 张用 cmpf 的谱面，用 `-captureAt` 记录噪声基线 |

**明确不做**：`set_resolution`（用户已删除）；`.vsc` 解析重写；把逻辑再抽一层框架；把 `Content/` 提交进仓库。

---

## 9. 排障手册

**脚本「完全没效果」的第一动作**：搜日志里的
`[Infinity/Creating] cmpf script <名字>:[类型] at line N.`。
脚本在某一行抛错后会被停用（直到区间重新进入），表现就是「一点效果都没有」。
先定位行，再判断是「函数没实现」还是「gimmick 没有默认值」。

**`get_mod_val` 报 `unknown gimmick`**：检查读取链的四层——store、时间轴轨道、VSP 图像/文本轨道、`ModDefaults`。
真实谱面第一次跑就报这个，通常是 VSP 声明了但时间轴没写的键。

**实机截图与之前不一致**：先在 `fx_TWIRL` 这类整屏旋转的谱面上排除噪声——同一二进制连跑两次
`meanAbsDiff` 可到 ~1.3、变化像素 2.2%（捕获落点差几帧 → 相位不同）。
用静态画面（`-no-proxy-postprocess`）或多跑取中位数再判断是否回归。

**键盘注入没反应**：游戏必须处于「正在游玩」而不是暂停（注入 Space 会切暂停）；
窗口要可见/前台（`SetForegroundWindow` 从脚本调用经常失败，用 computer-use 的 `activate_window` + `keypress`）。

**诊断结果可疑**：见 §2 的「`-executeMethod` 跑旧程序集」，先编译再执行，或连跑两次。

**构建完 exe 打不开/黑屏**：先确认 `Content/` 是否缺失导致占位皮肤路径异常，再用 `-placeholder` 起一次。

---

## 10. 参考资源

| 用途 | 路径 |
| --- | --- |
| 项目文档 | `docs/ARCHITECTURE.md`、`docs/GIMMICK.md`、`docs/ROADMAP.md`、`docs/PORT-KG.md`；cmpf 落地细节见 `docs/HANDOFF-2026-11-27-CMPF.md` |
| 原版 gmk 文档 | `E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2\documents\Custom Gimmick说明.md` |
| 原版 mpf 文档 | 同目录 `documents\自定义mpf脚本说明.md` |
| **原版 GML 源码** | 同目录 `codes\`（`custom_mpf_lexer/parser/registry/white_list_funcs`、`obj_custom_gimmick_*`） |
| 原版 shader | 同目录 `shaders\`；`E:\customstories\笔记_v2\CodeEntries` |
| 原游戏数据 | `D:\Steam\steamapps\common\vividstasis\原版游戏数据`（只读，别覆盖） |
| vsm 格式说明 | `E:\plain-vivid-launcher\dist\mods\Custom Songs Mod 3.4.1\文档\vsm格式说明.md` |

---

## 11. 接手后的前 30 分钟建议

1. 读本文 §1–§4，然后跑 §2 的编译 + 三套诊断，确认基线。
2. 打开 `AppController.cs:495–510` 看清每帧顺序，再打开 `ModValueStore.cs` 看 `Refresh` 的三段条件。
3. 用 `-autostart -song blastprocessing_davidjiang -difficulty ENCORE -captureAt 4000` 看一张真实 cmpf 谱面，
   并在脚本区间内按 Shift 再按 M，确认能弹消息（这条链路最容易在改动后坏）。
4. 从 P0 的 1 或 2 开始动手，改完立刻跑诊断 + 一张截图，再提交。
