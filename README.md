# Infinity/Creating — Vivid Stasis 自定义谱模拟器（Unity）

Windows 1.6.0 · [下载发行版](https://github.com/Frollsy/infinity-creating/releases/tag/v1.6.0) · [更新公告](docs/RELEASE-1.6.0.md) · [安装与 GMK 清单](RELEASE-README.md)

内置编辑器 **ICE（i/c editor）** 支持音符与演出编辑。[查看 ICE 演出编辑指南](docs/GIMMICK-EDITOR.md)。ICE 暂未完全经过人工测试，编辑重要作品前请先备份曲目文件夹。

读取 `Custom Songs` 里的 `.vsc` 自定义谱面并游玩：4 条主轨 + 左/中/右 bumper 轨，
判定/连击/分数按原版规则实现（依据见 `../vividstasis-sim/JUDGEMENT.md`），
渲染尽量 1:1 还原原版的 320×180 画面。
目前的打算是使用1280x720画面

![gameplay](docs/hold-connected.jpg)

## 命名

| 用途 | 值 |
|---|---|
| 品牌 / 展示名 | **Infinity/Creating** |
| 技术名（exe、数据目录、命名空间、日志前缀组件名） | `InfinityCreating` |
| 日志前缀 | `[Infinity/Creating]` |
| 编辑器菜单 | `Infinity/Creating/Run chart tests` |

它仍然是 **Vivid Stasis 自定义谱的模拟器**：谱面源、判定规则、贴图网格都来自 VS，
改名只是为了让这个工程有自己的身份，不再和游戏本身混称。

## 运行

**编辑器**：用 Unity 6000.3.28f1 打开本工程 → 打开 `Assets/Scenes/Main.unity` → Play。

**独立版**：已构建在 `Build/InfinityCreating.exe`（1600x900）。

谱面来源路径在 `Game.customSongsRoot`（默认 `D:\Steam\steamapps\common\vividstasis\Custom Songs`），
在 Hierarchy 里选中 `Main`（Game 对象）可以在 Inspector 改。默认从 `APO / ENCORE` 开始。

## 操作

| 键 | 作用 |
|---|---|
| `D F J K` | 四条主轨 |
| bumper | 不占用额外键：左 = D 或 F，中 = F 或 J，右 = J 或 K（和原版一致） |
| `A` | 切换自动播放（默认开） |
| `Space` / `Esc` | 暂停 / 继续（暂停时显示 PAUSE 面板） |
| `R` | 重开当前谱面（结算页也可直接再来一局） |
| `Q` | 退出对局回到选曲页 |
| `Enter` | 选曲页开始游戏 |
| `End` | 开发用：直接跳到结算页 |

## 现状

| 模块 | 状态 |
|---|---|
| `.vsc` 解析（C#，逐行对齐 `load_text_chart`） | ✅ 137/137 张与 Python 参考实现**完全一致**（事件数 + noteCount） |
| 判定核心（5 档窗口 / early-late / hold 头·片段·尾 / mine / bumper / combo） | ✅ 自动播放全 acrit，分数正好 **1,010,000**，combo = noteCount |
| 坐标系 | ✅ 原版 **320×180** 网格，1 世界单位 = 1 原版像素；判定线 y=144（Unity 36） |
| note 贴图 | ✅ 直接用原版 `sp_note_chip / hold`；**左轨蓝、右轨粉**（原版 `subimg = i>=2` 选帧） |
| hold | ✅ 三段式：尾锚点 -6、身体连到端帽、头过线后不再画头帽 |
| bumper | ✅ 三套：normal / timing(type 8) / mine(type 7)，画布 107/107/45、origin 53/53/22 |
| 轨道背景 / 判定区 | ✅ `sp_laneOverlay`（左蓝右红整块）+ `sp_holdnote_overlay`（判定线下 93×36，顶行即判定线） |
| 判定字 | ✅ 原版描边 `sp_judgements_2`（75×16）+ 右侧 combo |
| 滚动曲线 | ✅ 移植 `NoteMotion`（`scroll = op_note_speed/5+1`，默认 1.2 → 0.12 px/ms） |
| HUD 四角 | ✅ 2024 版式：整屏框、右上分数窗、左下曲名/作曲（**原版位图字体** nt_credits / nt_monacovs）、右下难度条+Level+数字、自动播放徽章 |
| **音频** | ✅ 已接（M1）：`music.ogg` → `AudioSource`，`AudioClock` 用 `AudioSettings.dspTime` 当唯一时基；起始位置照原版 `cc_Create:109`（`min(firstNote-1.5s, 0) - 1.5s` 前奏），音频用 `PlayScheduled` 对齐 0 点；实测 1/2/3s 音画偏差 0.0ms |
| 选曲 UI | ✅ 列表式选曲、搜索、难度过滤、曲名/BPM 排序、曲绘缓存和键盘/鼠标导航 |
| note motion mods | ✅ 基础滚动、`xoffset(+ind) / beat / noterot / notealp(+ind) / freeze / drawuntil` 已接 |
| 动态背景粒子 | ✅ `particlexpower / particleypower` 的 60Hz 累计位移，以及 `pburstleft/right + pburstspeed` 已接 |
| `.vsp / img*` 图片 | ✅ 静态图、横向动画条带、平移/旋转/缩放/斜切（`imgskewx_` / `imgskewy_`，走 `InfinityCreating/VspSprite` 剪切着色器）/颜色/alpha/帧索引和时间偏移已接；图片按 VSP 层优先级排序 |
| GMK 全局图层 | ✅ 轨道、按住 Hold、note、打击特效、背景粒子和 VSP 图片共用一套绘制优先级 |
| Gameplay HUD 图层 | ✅ 分数、曲名、难度、combo 和判定字改为世界空间 SpriteRenderer；VSP `1001` 可覆盖 |
| 谱面文本 | ✅ `<diff>_text_<id>.txt` 与旧版 `<diff>_text.txt`；beat 切换、特殊字符、每 ID 的位置/旋转/颜色/alpha/缩放/间距/宽度/对齐已接；文本进入 proxy capture，公共包无原版字体时使用系统字体 fallback |
| 帧率 / 垂直同步 | ✅ 显示设置使用原版 FPS 档位和 VSync 开关，并持久化到存档 |
| Legacy proxy | 🟡 已完成 RenderTexture 捕获、裁切、平移、缩放、旋转、alpha、mask/feather、sine、梯形投影、最终合成与后处理 |
| 其它 VSM 演出 | 🟡 `plaudite_pburst`、`imgskew*` 已接；`.vsv` 仍使用恒等映射并告警 |
| 自定义 MPF（`cmpf/`） | ✅ 词法/解析/字节码 VM、`::Init:: / ::Main:: / ::Finish::` 区间调度、白名单函数与 `#RISK_LEVEL` 权限、`call_callback_mod` 全部回调型 gimmick、`log_mpf.*` / `mpfruntime.*` 日志与屏幕错误提示 |
| gimmick 值存储 | ✅ `ModValueStore` 覆盖层（store → 时间轴 → 出厂默认），全部采样器统一走 `ModRead` |
| `.vsc 时间组` | ✅ aff 式 `timinggroup(...){...}` 块：`speed`、`density`/`density(ms,bpm)`、`noinput` 假 note、显式 `id`、`//` 注释；块不能嵌套，块内拒绝 type 3 |
| 组级 gmk | ✅ `...groupN` 轨道，支持整组与车道×组；偏移/旋转是增量，透明度/滚动是倍率；缺失组会在加载时警告 |
| 皮肤 | ✅ `changeskin` 值 0..3 = normal / stopmotion / extendnova / stargazers（受 `ENABLE_SKIN_CHANGE` 门控）；`chorus_greenleft_overlay` 按原版做 8-bit 分档烘焙（Allison 混合） |
| 暂停 / 结算 | ✅ PAUSE 面板、结算页；全部判定完成后在 `max(谱面结束, 音乐结束)` 自动进入，音频停止 |

> 完整路线图见 [docs/ROADMAP.md](docs/ROADMAP.md)；
> 时间组给谱师的说明见 [docs/VSC-TIMINGGROUP.md](docs/VSC-TIMINGGROUP.md)，给制谱器开发的格式规范见
> [docs/VSC-TIMINGGROUP-SPEC.md](docs/VSC-TIMINGGROUP-SPEC.md)；
> 从 KuroakiGimmick 能移植什么见 [docs/PORT-KG.md](docs/PORT-KG.md)；
> **接手开发请先读 [docs/HANDOFF-2026-11-13.md](docs/HANDOFF-2026-11-13.md)**；
> 分层、硬规则与重构计划见 [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)（提交前请过一遍）。

## 结构

```
Assets/
  Scripts/
    Chart/VscChart.cs       .vsc 解析（返回事件流 + 警告）
    Chart/VsmTimeline.cs    .vsm 解析、BPM 正反查和确定性 mod 轨道
    Chart/VspCatalog.cs     .vsp 图层/图片声明、资源预检和稳定排序
    Chart/ChartLibrary.cs   扫描 Custom Songs、读 info.json 元数据
    Play/PlaySession.cs     判定 + 计分（纯 C#，无 Unity 依赖，可单测/headless）
    Play/NoteMotion.cs      逐帧 NoteMotion 快照和 7 轨滚动公式
    Play/ImageMotion.cs     `.vsp` 图片逐帧姿态快照和 img* 公式
    App/AppController.cs    状态机（Boot/SongSelect/Play/Results）+ 歌单/谱面/时钟
    App/AudioClock.cs       音频时基（dspTime），可退回手动累加
    App/AppSettings.cs      输入 offset / note speed（纯数据）
    View/PlayfieldView.cs   对象池渲染、轨道/判定区、note/hold/bumper sprite
    View/GimmickImageView.cs `.vsp` 图片 SpriteRenderer 图层
    View/RenderPriority.cs   GMK/VSP 共用的全局绘制优先级
    View/HudView.cs         游戏中 HUD（读 HudState 快照）
    View/HudSpriteView.cs   可参与 GMK 排序的世界空间 gameplay HUD
    View/PauseView.cs       暂停面板
    View/ResultsView.cs     结算页
    Audio/TrackPlayer.cs    music.ogg 加载 / 暂停 / 重同步
    Game.cs                 装配：相机/视图/输入/音频/快照 → AppController
  Editor/
    SetupScene.cs           生成 Assets/Scenes/Main.unity
    ChartTests.cs           批量对拍 + 自动播放断言 → TestReport.txt
      NoteMotionOracle.cs     生成参考实现数值对拍样本
      ImageMotionOracle.cs    生成 VSP/img* 数值对拍样本
      BuildScript.cs          构建 Build/InfinityCreating.exe
    StreamingAssets/oracle.tsv 参考实现生成的期望值（137 行）
  ```

  > 本仓库**不包含**原版游戏的任何美术、字体、音频或脚本导出物。运行需要的 `Content/`
  > 目录、谱面与音频由使用者从自己拥有的游戏副本中提供，`Content/` 不入版本库。

## 验证

```powershell
# 解析对拍 + 自动播放断言（结果写到 TestReport.txt）
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile 'E:\vs-tests.log'

# 构建
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile 'E:\vs-build.log'
```

当前基线：`parsed=137 parseErrors=0 compared=137 mismatches=0`，
4 张抽样谱自动播放 `perfect=True score=1010000.0`。

完整 note motion 另做 53 张谱、100ms 网格和事件边界采样；独立 Python Oracle：

```powershell
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.NoteMotionOracle.Export `
    -noteMotionOracleOutput 'E:\infinity-creating\TestArtifacts\note_motion_samples.tsv' `
    -logFile 'E:\vs-note-motion-oracle.log'
python tools\vsm_note_motion_oracle.py
```

`.vsp / img*` 使用同一套事件、100ms 网格和独立 GML Oracle：

```powershell
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' `
    -executeMethod InfinityCreating.EditorTools.ImageMotionOracle.Export `
    -vspImageOracleOutput 'E:\infinity-creating\TestArtifacts\vsp_image_samples.tsv' `
    -logFile 'E:\vs-vsp-oracle-export.log'
python tools\vsp_image_motion_oracle.py
```

## 下一步

时间组（速度 / 长条密度 / 假 note / 组级 gmk）已经完成，cmpf 与参考实现的语义差异也收了一轮。
后续优先：组级静态视觉（tint / order / skin）、图形化制谱器、更多真实谱面的时间组回归，
以及 `.vsv` 实装。详见 [docs/ROADMAP.md](docs/ROADMAP.md)。
