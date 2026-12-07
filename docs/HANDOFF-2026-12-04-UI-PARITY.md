# 交接：Infinity/Creating — 2026-12-04（UI 对齐批 / 特效偏移 / 六维面板）

> 给下一个接手的模型：这份文档只写「接手必须知道的事」。逐字段语义看 [GIMMICK.md](GIMMICK.md)，
> 分层原则看 [ARCHITECTURE.md](ARCHITECTURE.md)，功能清单看 [RELEASE-README.md](../RELEASE-README.md)。
> 需求清单在仓库根的 [`000ui-better.txt`](../000ui-better.txt)（9 条，本轮又推进 2 条）。

---

## 0. 一句话状态

第 1 条（特效偏移）与第 7 条（选曲界面六维）都已完成并实机验证；工作区**未提交**，HEAD 仍是
`814afca release: 1.2.0 ...`，`BuildInfo.Version = 1.2.0`。剩余：第 5 条（菜单/选曲 FPS）、
第 9 条（延迟校准界面）、第 8 条（preview.ogg 预览）、第 3 条两个尾巴（DF 倒计时、stopmotion 计数）。

| 项 | 值 |
| --- | --- |
| 工作目录 | `E:\infinity-creating` |
| 引擎 | Unity **6000.3.28f1**，编辑器 `D:\unities\editors\63LTS\Editor\Unity.exe` |
| 曲库根 | `D:\Steam\steamapps\common\vividstasis\Custom Songs`（`ChartLibrary.DefaultRoot`） |
| 原版游戏 | `D:\Steam\steamapps\common\vividstasis\VIVIDSTASIS.exe`，当前版本 **6.2.2.2** |
| 原版缓存 | `%LOCALAPPDATA%\VIVIDSTASIS\Custom Songs\<曲目>\<难度>.stats_custom` / `.vmv` |
| 测试报告 | `TestReport.txt`（仓库根，每次 `ChartTests.RunAll` 覆写） |
| 构建产物 | `Build/InfinityCreating.exe`（约 90 MB，`Build/` 不入库） |
| 未提交改动 | `git status --short` 约 46 条（14 个 M、其余新增 meta/文件） |

---

## 1. 必跑命令与「必须先知道的三件事」

```powershell
$U = 'D:\unities\editors\63LTS\Editor\Unity.exe'
$P = 'E:\infinity-creating'

# 编译（顺带产物）
& $U -batchmode -quit -nographics -projectPath $P `
     -executeMethod InfinityCreating.EditorTools.BuildScript.Build `
     -logFile "$env:TEMP\build.log"      # 成功标记：build Succeeded size=... errors=0

# 全量测试（注意：不要加 -nographics）
& $U -batchmode -quit -projectPath $P `
     -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll `
     -logFile "$env:TEMP\tests.log"      # 结果看仓库根 TestReport.txt
```

**坑 1：测试不要带 `-nographics`。** 没有图形设备时 `CheckGimmickSine` 会假失败
（`gpu=False`），整套报 1 个 fail。带显卡跑就是全绿。

**坑 2：不要用 PowerShell 写含中文的 `.cs`。** 本机 Windows PowerShell 的 `Get-Content -Raw` /
`Set-Content` 会按 ANSI(GBK) 往返，把中文字符串变成乱码、还会吃掉闭合引号（本轮踩过，
`Game.cs` / `ResultsView.cs` 各修了一次）。改代码只用 edit/write 工具或 Python(UTF-8)。

**坑 3：批量改代码前先 `git status`。** 工作区有大量未提交改动，`git checkout` 会丢一整轮工作。

---

## 2. 本轮（2026-12-04）改了什么

### 2.1 第 1 条：特效偏移 `op_gimmick_offset`

原版有三个偏移，都在 `BeatFromBPMListAndTime` 里**相加后**参与走带换算：

（原版行为说明，不附代码）

- 判定只用 `timing`；音符渲染用 `timing + visual`；**gimmick 时间轴用三者之和**。
- 所以第三个滑条 = 只推特效，不动音符、不动判定。

IC 里的落地：

| 位置 | 改动 |
| --- | --- |
| `App/AppSettings.cs` | 新增 `GimmickOffsetMs`（默认 0，`Clamp` ±300，`Clone` 复制） |
| `App/SaveData.cs` | `version` 3 → **4**，新增 `gimmickOffsetMs`；老存档缺字段读出即 0，无需迁移分支 |
| `App/AppController.cs` | 新增属性与 `GimmickTimeMs => NowMs - Timing - Visual - Gimmick`；`ApplyPlaySettings` 接收；帧更新里 `Mods.Refresh`、`CmpfHost.Update`、`CmpfScripts.Update`、playspeed/jumpto 跨界判定、`cc.mod_*` / `currentbeataccurate` / `bpm` / `bps` 全部改用 gimmick 时间 |
| `Play/NoteMotion.cs` | `Sample`/`SampleInto` 增加可选 `modTimeMs`（NaN=跟随视觉时间）：**mod 按 gimmick 时间采样，`ScrollTimeMs` 仍用视觉时间**，所以调特效偏移不会让音符位移 |
| `Game.cs` | 所有 gimmick 图层切到 `app.GimmickTimeMs`：背景粒子光晕、plaudite burst、gimmick images、checker、slash、side thing、df、star、firework、text、distorted background、native overlay / draw fixed / end blip、`uialpha` / `hide_combo`。音符渲染、命中特效、按键光束仍用 `app.VisualTimeMs` |
| `View/HudView.cs` | `HudState` 增加 `GimmickOffsetMs` |
| `View/SettingsView.cs` | 游玩页新增第 3 行「特效偏移 / 调整特效出现的时机」，在视觉偏移与音符流速之间；`GameplayRowCount` 11→**12**、`GameplayLeftRows` 5→**6**（左 6 右 6），后续行索引整体 +1 |
| `View/ResultsView.cs` | 结算页底部第三列显示「特效偏移 ±N ms」（`P(1560,786,240,28)`，视觉偏移挪到 `P(1300,786,260,28)`） |
| `Editor/ChartTests.cs` | 新增 `CheckGimmickOffset` 套件并挂进 `RunAll` |

行为变化提醒：offset 非 0 时，`playspeed` 与 `jumpto_beat` 的触发时刻也随 gimmick 时间移动
（原版就是按走带取的）。默认 0 时与旧行为逐位相同，原有测试全部照过。

### 2.2 第 7 条：选曲界面六维（前一轮完成，本轮修了精度）

面板：`View/ChartStatsPanel.cs`，位置 `1024..1340 × 690..934`（难度按钮下方、开始游玩键左侧），
六行 `CHIP/TECH/STREAM/CHORD/BURST/GIMMICK`，标签 84px + 条 114px + 值框 90px（右对齐，
13–14px 字，容得下 12 位数字，不会被 `TextClipping.Clip` 截断）。条按 `value/200` 填充，
`>200` 走原版那套「彩虹底 + 白色溢出段」，颜色 `hsv(55+200*v/200)`，GIMMICK==0 时整行隐藏。
数字即时、条做 0.2/帧（≈83ms 时间常数）缓动。

计算层：`Chart/ChartStats.cs`（`SongData`/`GetSongStats` 移植）+ `Chart/ChartStatsService.cs`
（worker 线程缓存，只保留最新请求）+ `Chart/VscLineScanner.cs`（流式行读取，64KB 窗口、
2048 字符行长上限，140MB 谱也不会展开成大字符串）+ `Audio/OggDuration.cs`（不解码读 OGG 时长）。

**关键精度发现（本轮末尾）**：原版对自定义谱走的是 `parseSongDataFromText` → `load_text_chart()`，
后者在交给统计前会 `array_sort(notes, 按时间)`，而 GameMaker 的排序**不稳定**，同毫秒音符
（和弦）被重排。`jackStat`/`chainStat` 依赖列表相邻、`averageDensity` 依赖「0.2 折扣落在和弦第几个
音符上」，因此这三项与逐行扫描不一致；计数类完全一致。证据：146 张带缓存谱里
`multiNoteCount == 0` 的 11 张，jack/chain/averageDensity 与引擎逐位相同。

于是改成**优先读引擎自己的数**：`ChartStats.TryReadEngineCounters(...)` 用原版同一套校验和
（`sha1(.vsc)`，有 `.vsm` 时再拼 `sha1(.vsm)`，即 40 或 80 位 hex）比对 `.stats_custom` 的
`checksum`，命中就用它的 10 个计数器再套六条公式；未命中/缺文件退回扫描。实机 volcanic_svc
现在与原版逐字相同：`286 / 309 / 305 / 322 / 842 / 100`。

同时修了路径问题：**`.vmv` 是游戏写在 `%LOCALAPPDATA%\VIVIDSTASIS\Custom Songs\<曲目>\` 里的**，
不在谱面目录；`SongSelectView.BuildStatsQuery` 现在优先读镜像目录，读不到才回退谱面目录。

---

## 3. 新增/关键文件地图

| 文件 | 职责 |
| --- | --- |
| `Chart/ChartStats.cs` | 六维计算：`FromFile` / `FromText` / `TryReadEngineCounters` / `EngineChecksum` / `ReadModWeight` / 显示辅助（`FormatValue` `BarFraction` `HueOf` `OverflowFraction` `ShowsGimmickRow`）。含全部防崩兜底 |
| `Chart/ChartStatsService.cs` | `ChartStatsQuery` + 缓存/worker；`Compute` 先查引擎缓存再扫描；`ClearCache`（F5/刷新曲库会调） |
| `Chart/VscLineScanner.cs` | `.vsc`/`.vmv` 流式行扫描器（Span 输出，超长行跳过） |
| `Audio/OggDuration.cs` | OGG granule/sampleRate 读时长，失败返回 0（上层回退到最后音符时间） |
| `View/ChartStatsPanel.cs` | 六维面板绘制 |
| `Play/NoteMotion.cs` | 音符运动快照（本轮新增 `modTimeMs` 分路） |
| `Play/PaceGrade.cs` | 评级预估（第 3 条） |
| `View/FcAcOverlayView.cs` | 原版全屏彩虹/紫带 + 钻石尘（第 2/4 条） |
| `View/PressIndicatorLayer.cs` | 轨道按下光束（临时追加项） |
| `App/FocusPolicy.cs` | 失焦暂停/静音/帧率策略 |
| `Editor/ChartTests.cs` | 全部回归套件（当前 64 套） |

原版对照代码位置（旧 笔记，注意可能比 6.2.2.2 旧）：`本地参考笔记`；

```powershell
  'D:\Steam\steamapps\common\vividstasis\原版游戏数据' `
  -c gml_GlobalScript_LoadSongData -o "$env:TEMP\vivid_code"
# 相关段名：gml_GlobalScript_parseCustomSongData、gml_GlobalScript_CustomSongs（内含 load_text_chart）
# 找段名可用 load -s <脚本.csx>，脚本里遍历 Data.Code 打印 Name.Content
```

---

## 4. 验证结果（本轮最后一次全绿）

```
build Succeeded size=90153403 errors=0 -> E:\infinity-creating\Build\InfinityCreating.exe

ChartTests.RunAll（带显卡）:
  chart stats checks failed=0
    STATS engine checksum -> ok
    STATS engine cache tech=309.22 stream=305.09 chip=286.34 chord=321.75 burst=841.60 gimmick=100.05 cached=True -> ok
    STATS engine cache stale -> ok            # 篡改 checksum 必须回退扫描
    STATS library note-count parity compared=154 mismatched=0 -> ok
    STATS golden APO/FINALE ... -> ok
  gimmick offset checks failed=0
    GIMMICKOFFSET settings default/clamp/clone -> ok
    GIMMICKOFFSET save round-trip -> ok
    GIMMICKOFFSET clock visual=970 gimmick=970 -> ok
    GIMMICKOFFSET note-motion mods plain=10.0 shifted=12.5 scroll=1000/1000 -> ok
  SETTINGS columns rows=12 ordered=True leftMax=1116 rightX=1154 gap=True -> ok
  含 failed=0 的套件：64
```

实机截图（`TestArtifacts/`）：
- `settings-gimmick-offset.png` — 设置→游玩，12 行布局，第 3 行「特效偏移」
- `songselect-stats-volcanic.png` — 选曲六维 286/309/305/322/842/100（与原版截图逐字一致）
- `songselect-stats-apo.png` / `songselect-stats-aegleseeker.png` — GIMMICK 有/无两种情况

已知可忽略的测试噪音：
- `volcanic_svc/Encore` 的 oracle 行报 MISMATCH：`Assets/StreamingAssets/oracle.tsv` 记录的是
  10-18 版谱面（1605 行），当前谱是 12-03 重导（1873 行）。与代码无关。

---

## 5. 未完成项与入口

### 第 5 条：主菜单 / 选曲界面 FPS
未动。选曲页每帧 `SongSelectView.Draw` 会重建过滤列表（`query.Apply`）并即时绘制 IMGUI；
`ChartStatsPanel` 已做「只有选择变化才请求」。下一步建议先量：给 `Draw` 加一次性计时日志
（`Time.realtimeSinceStartup` 差值），确认瓶颈在 `SongQuery.Apply`、`GUI.DrawTexture` 数量，
还是 jacket 纹理上传。

### 第 8 条：preview.ogg 预览
完全没做（`Assets/Scripts` 里没有任何 `preview` 引用）。原版规则：选曲界面播 `preview.ogg`，
没有就退 `music.ogg`。注意 `TrackPlayer.Load` 是 `UnityWebRequestMultimedia`（整段解码），
做预览需要单独一个短生命周期 AudioSource + 淡入淡出 + 切歌取消。

### 第 9 条：延迟校准界面
没做。原版 `o_timing_calibration_Step_0` 的算法（旧 笔记 可查）：0.5s 一拍、5 拍一循环、
取 8 次样本平均，两阶段分别写 `judge_offset` / `visual_offset`。落地点：设置页「游玩」里的
「偏移矫正」入口（原版 `define_options.gml` 里 type:2 的 `scene_calibration`）。

### 第 3 条的两个尾巴
- **DF 的 `COUNTDOWN`**：`AppController.cs:97` 只有一句注释「Reserved for a future countdown」，
  没有实现。原版是 df（Distorted Fate）谱面的开场倒计时。
- **stopmotion 的按循环计数连击显示**：`View/NoteSkinView.cs` 已有 `*_stopmotion` 皮肤帧，
  但没有「按 stopmotion 循环数显示 combo」的逻辑。

### 其它已知偏差
- **未复刻不稳定排序**：没有原版缓存的谱（原版没打开过的）会走扫描，和弦密集时 TECH 可能差几个点。
  打开一次原版即完全一致。
- **offsets 不乘 `song_speed`**：IC 的 `NowMs` 本身是变速后的走带时间，三个偏移都按走带 ms 计；
  原版按真实 ms 计再乘 `song_speed`。只有 playspeed 谱、且偏移非 0 时才有可感知差异。
- **假音符（`timinggroup{noinput}`）不计入六维**：与「玩家实际要判定的集合」对齐，是刻意选择。

---

## 6. 其它注意事项

1. `Content/` 是美术输入，**永不入版本库**；`Build/`、`TestArtifacts/` 是产物/工件。
2. `Build/Save/InfinityCreating.json` 是本地存档；调试截图改过 `lastSong/lastDifficulty` 后要复原
   （本轮已复原成 `Self / ENCORE`）。
3. 实机验证流程：直接启动 `Build/InfinityCreating.exe`，主菜单 `↓` 到「选择歌曲」/「设置」再 Enter。
   截图用 Windows COM（`mcp__wincu__*`）先 `list_windows` 找 hwnd，再 `screenshot`/`keypress`。
4. 测试会写 `TestArtifacts/*.vsc`、`*.stats_custom` 等临时文件并自行删除；`TestArtifacts` 里
   历史日志较多，不要当源码依赖。
5. 不要提交/推送，除非用户明确要求（本轮没有提交）。
6. 原版是**联网/离线两态**：离线启动会先弹「An internet connection is required…」，按任意键继续。
7. `VIVIDSTASIS.exe` 直接双击可跑（不需要 Steam 客户端在线），验证原版行为时注意它启动较慢（~20s）。

---

## 7. 建议的接续第一步

1. 跑一次编译 + `ChartTests.RunAll`（带显卡），确认 64 套 `failed=0`、`TestReport.txt` 无 `failed=[1-9]`。
2. 打开 `000ui-better.txt`，从第 5 条（FPS）开始：先量后改，别先重写绘制。
3. 动任何含中文的 `.cs` 时，只用 edit/write 工具或 Python，改完 grep 一次中文字符串是否还在。
