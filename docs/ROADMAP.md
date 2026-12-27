# 项目路线图

> 定位：**本地 VS 自定义谱（`.vsc`）模拟器 / 播放器**。
> 目标不是"复刻整个游戏"，而是**把一张自定义谱跑到和原版几乎一样**：判定正确、画面还原、有声音、能玩、能选曲。
> 不做的：在线功能、账号、排行榜、完整 UI 复刻、`.vsm` / CGMK 编辑器格式。

---

## M0 — 已完成（基线）

| 能力 | 验收证据 |
|---|---|
| `.vsc` 解析 | 137/137 张与 Python 参考实现事件数 + noteCount **完全一致** |
| 判定 / 计分 | 4 张抽样谱自动播放 **1,010,000**（combo = noteCount） |
| 原版网格 | 320×180；轨位 126/149/172/195，bumper 137/160/183，判定线 144 |
| 原版贴图 | chip / hold / bumper×3 套 / laneOverlay / holdnote_overlay / judgements（描边版） |
| 滚动曲线 | `NoteMotion`，`scroll = speed/5+1`（默认 1.2 → 0.12 px/ms） |

---

## M1 — 音频与时基（P0，最优先）

**为什么先做**：现在 `nowMs` 是 `Time.deltaTime` 累加，是个"没有音源的时钟"。判定、渲染、速度全挂在它上面，
越晚换越贵；而且没有声音就不能真玩、选曲也没意义。

- 读谱包里的 `music.ogg`（`UnityWebRequestMultimedia` 或 `AudioClip.Create` + 流式解码），走 `AudioSettings.dspTime` 做唯一时基
- 谱面/玩家双 offset：`op_timing_offset`（判定）+ `op_visual_offset`（显示），可分别调
- 暂停 / 恢复 / 重开时保持相位正确；切歌时释放旧 clip
- 支持 `music.ogg` 缺失的谱包（静音模式，用墙钟）

**验收**
- 自动播放仍 1,010,000；暂停 5 秒继续，谱面时间与音频误差 < 10 ms（录屏逐帧对拍）
- HUD 时间与音频位置一致（`AudioSettings.dspTime - startDsp`）

## M2 — 可玩性（P1）

- 真人判定走查：early/late、hit window、hold 松开、mine 触发、bumper 双键
- 输入延迟校准页面（点 8 次取中位数，写进 offset）
- 失败/重开、暂停菜单（原版风格的 PAUSE）
- 结算页：分数 / acc / 各判定数量 / FULL COMBO / ALL CRITICAL 标记
- 键位自定义（写 JSON 到 `Application.persistentDataPath`）

**验收**：手打一张 ENCORE 全连；故意早按/晚按能命中对应窗口并显示正确判定字。

## M3 — 主界面、设置与选曲（已完成）

- 纯黑列表：曲绘、曲名、作者、BPM、难度胶囊
- 鼠标导航：滚轮滚动、悬停高亮、点击进难度、ESC 返回
- 搜索 / 按难度筛选 / 曲名和 BPM 排序
- 记住上次选中的曲目与难度（游戏根目录 JSON 存档）

已实现现代深色主界面、独立设置页、列表式选曲、曲绘缓存与自动占位图、
中文搜索、难度筛选、曲名/BPM 排序，以及鼠标和键盘双导航。“继续”会回到
上次成功游玩的曲目与难度；最高分和最近游玩历史仍不在当前版本范围内。
结算页也已统一为同一套深色现代视觉。

热重载约定：按“重来”重新读取 VSC/VSM 的结构状态，失败保留旧局；歌曲元数据通过
选曲页 `F5` 或“刷新曲库”按钮手动重扫，不使用文件监听。

## M4 — 保真度（进行中）

- **基础 NoteMotion（已完成）**：`.vsm` 的 `scrollspeed / velocity / scrollind / yoffset(+ind) / wave / driven / boost_time(+ind) / boost_distance(+ind)` 已由逐帧快照驱动普通 note 与 Hold
- **Note 视觉属性（已完成）**：`xoffset(+ind) / beat / noterot / notealp(+ind) / freeze / drawuntil` 已接入快照、绘制、命中特效和独立 Oracle
- **动态背景粒子（已完成）**：`particlexpower / particleypower` 使用 60Hz 累计位移；`pburstleft/right` 与 `pburstspeed` 使用确定性 hash、密度和 4 秒寿命
- **`.vsp / img*` 图片层（已完成）**：静态图、横向动画条带、层排序、`imgx / imgy / imgrot / imgscalex / imgscaley / imgcolrgb / imgalp / imgidx` 与三个图片时间偏移已接；`imgskew*` 暂告警
- **`.vsv` 变速（暂缓）**：原版通过 `_svCachedDist` 与 `warpedTime` 做距离积分；当前没有正式谱面使用 `.vsv`，有样谱后再实现
- **皮肤系统**：normal / stopmotion / extendnova / stargazers；皮肤决定 hold 头尾贴图（不再复用 chip）
- **专项特效**：plaudite/starcrashers 等对象专用粒子、combo 字体和判定字动画
- **轨道与判定区透明度（已完成）**：`bgalph` 驱动轨道底图，`holdoverlayalpha`
  独立驱动判定区；支持逐帧插值、easing、默认值和 `_`。
- **legacy proxy（基础、mask、最终后处理完成）**：RenderTexture 捕获、裁切、平移、缩放、旋转、alpha、
  全画面 `shcl/shcr/shct/shcb` mask、四边 feather、proxy-only 动态 `hom` 历史、footer mask、
  每个 proxy 的 sine shader、`prtrX/prtrY` 透视 homography、1280×720 最终 composition RT，
  以及 `custom_main` / `ram_main` 后处理已接；HUD chrome 已进入捕获，Combo/判定仍是固定
  Draw GUI。`proxyMode00` 已接；背景黑底可通过 VSM `proxyblackbg=0` 切换为非原版模式。
  `.vsm` `mpf` 的 quake/spin3D/wiggle/swirl 与 ram/00 proxy 回调已接；
  RAM/00 Draw-GUI overlay 已接；谱面文本层已接（beat 切换、多 ID mod、legacy fallback，
  并进入 gameplay/proxy capture）。下一项是当前语料实际使用的专项 UI/粒子：
  `fx_glow`、checker、star、slash、distorted-fate 等（保留 720p，不启用 pixelate）

**当前验收**：53 张 NoteMotion 目标谱面的 102,723 个去重时间点通过独立 GML Oracle；
13 张 VSP 图片谱、1,551 个图片实例、51,128 条图片事件和 157,248 个时间点通过语料扫描，
1,232,364 个 C# 图片姿态与独立 GML Oracle 全部一致。后续仍需完成代表性谱面的同帧视觉截图。

## M5 — 打磨与分发（P3）

- 设置持久化（音频/显示/玩法/键位）、窗口与分辨率、全屏
- **帧率 / 垂直同步（已完成）**：原版 `30..1000` FPS 档位与 VSync 开关已接入显示设置并持久化
- 性能：对象池（已 400）、避免每帧分配、GC < 1KB/帧
- 打包 zip + 使用说明（**不含**游戏音频/完整美术，只带我们的代码与自绘资源）

---

## 约束与风险

| 项 | 说明 |
|---|---|
| 版权 | 游戏音频、完整贴图**不入库**；贴图只在本地从 `原版游戏数据` 提取用于验证；发布时用自绘或留空 |
| 第三方代码 | `KuroakiGimmick` 作者声明 WTFPL，移植的 `NoteMotion` 已在文件头注明来源 |
| 数据源 | 只读 `.vsc` 及其同目录 `.vsm` / `.vsp`；`.cgmk` / `chart.json` 原生 gmk 不在当前范围 |
| 规模 | 最大谱 3.2k notes，137 张共 32.9 万事件；现有对象池与解析性能足够 |
| 平台 | Windows 优先（`Custom Songs` 路径、`原版游戏数据` 提取都基于 Windows） |

---

## 建议节奏

1. **M1 音频**（1 个里程碑，先把时基换掉，后面所有东西都受益）
2. **M2 可玩性**（让"能玩"成立）
3. **M3 选曲**（让它像个成品）
4. **M4 保真度**（按兴趣挑：mods 或皮肤）
5. **M5 打磨**

## 剧情节点与视觉小说移植路线图

评估基于本机的原版 GML 转储、Steam 安装数据和当前 i/c 源码。建议第一版交付一条完整的原创章节流程，用可读的本地剧情包串起流程图、对话、打歌、结算和存档。原版章节兼容单独立项，先验证资源和谱面依赖，再估章节数量与逐场转换的工期。

### 原版运行链

```mermaid
flowchart LR
    Input["node.vsd 与剧情元数据"] --> Map["节点图与当前焦点"]
    Save["进度、标志、已解锁节点、电池"] --> Map
    Map --> Gate["显示条件、前置节点与解锁确认"]
    Gate --> VN["剧情脚本 → 协程与演出"]
    Gate --> Song["歌曲节点 → 难度确认 → 游玩"]
    Gate --> Room["专用房间与特殊玩法"]
    VN --> Map
    Song --> Result["结算与返回路由"]
    Result --> Map
```

| 环节 | 从原版核实的行为 |
| --- | --- |
| 节点数据 | `load_event_nodes` 读取 20 列 TSV，按章节基点加 30 像素格距生成坐标，解析前置、方向覆盖、镜头偏移、提示和警告。节点编号是数组索引，达成普通或 Alpha 进度门槛时，后续行可以覆盖同 ID 的定义。当前本机主表有 283 行、276 个不同 ID，7 个 ID 各有两种定义，含小数进度门槛。 [节点表](D:/Steam/steamapps/common/vividstasis/node.vsd) · [GML 加载器](E:/vivid_code_all/CodeEntries/gml_GlobalScript_load_event_nodes.gml) |
| 解锁与进入 | 流程图分别计算显示条件、前置解锁、剧情标志和费用。付费解锁会扣电池并落盘，进入剧情前可显示警告。已解锁、已读和可进入要分开建模。原版读档用 `truecost` 初始化，节点刷新另看运行时 `cost` 与前置条件。直接照一个布尔值做会改变进度。 [流程图初始化](E:/vivid_code_all/CodeEntries/gml_Object_o_eventline_Create_0.gml:43) · [节点刷新](E:/vivid_code_all/CodeEntries/gml_Object_o_eventnode_Other_10.gml) · [确认与扣费](E:/vivid_code_all/CodeEntries/gml_Object_o_eventline_Step_0.gml:219) |
| 分流与返回 | 类型 0 是普通节点，2 走难度确认并指定通关后返回流程图，3/6 直接进房间。剧情类型通常交给 `load_scene`，类型 8 可能随进度转进专用玩法。退出、失败、通关、重试要分别验证，原版的歌曲启动接口本身就区分这些返回目标。 [歌曲节点确认](E:/vivid_code_all/CodeEntries/gml_Object_o_eventline_Other_11.gml) · [歌曲启动](E:/vivid_code_all/CodeEntries/gml_GlobalScript_start_song.gml) · [节点分流](E:/vivid_code_all/CodeEntries/gml_Object_o_eventline_Step_0.gml:221) |
| 视觉小说 | `o_cutsceneConductor` 启动剧情脚本返回的协程。脚本同时包含即时命令、等待文本完成或确认、固定延时、条件分支和段落切换。文本框区分文字已显示与玩家已确认，立绘的移动、换表情和淡入淡出可以跨对白继续。章节结尾按脚本决定写入哪些标志、返回流程图还是另进一间房。 [演出控制器](E:/vivid_code_all/CodeEntries/gml_Object_o_cutsceneConductor_Create_0.gml) · [对白等待](E:/vivid_code_all/CodeEntries/gml_GlobalScript_Dialogue_Box_Handling.gml:48) · [立绘操作](E:/vivid_code_all/CodeEntries/gml_GlobalScript_Portrait_Handling.gml) · [段落结束分流](E:/vivid_code_all/CodeEntries/gml_GlobalScript_ss_c1_e1_3.gml:235) |

原版还有一套 `obj_cutsceneHandler` 和 `ExecuteDialogueCommand` 驱动的短文本命令流，可作为文本框和背景指令的参考。正式章节采用的协程覆盖范围更大。安装目录里的 **Custom Episodes Mod** 样例额外提供了 `story.json` 的角色表、逐条命令和外部素材路径，可作为自定义章节格式的候选输入。要承诺整包兼容，需先对照真实剧集的命令和素材清单。 [短文本命令](E:/vivid_code_all/CodeEntries/gml_GlobalScript_ExecuteDialogueCommand.gml) · [外部剧集样例](<D:/Steam/steamapps/common/vividstasis/Custom Episodes/_example/story.json>)

### i/c 接入与阶段验收

- **流程状态**放在纯 C#。节点定义、解锁判定、演出指令解释和进度分别建模。节点以包 ID 加节点 ID 定位，场景用稳定的段落 ID，选曲用显式曲目 ID 和难度。节点返回时恢复流程图焦点。游戏页通过现有谱面入口和结算模型运行，给对局附带一个剧情来源与返回上下文，常规选曲、编辑器试玩和剧情对局各走自己的退出路径。 [当前应用状态机](../Assets/Scripts/App/AppController.cs) · [当前结算返回](../Assets/Scripts/Game.cs:1896)
- **演出播放**用声明式指令和可测试的等待状态。起步支持对白、旁白、姓名框、背景、立绘显示／移动／换表情、BGM、SE、淡变、延时、跳段和结束。分别记录等待输入、等待毫秒和等待演出完成。素材由 i/c 的资源层按包解析。使用独立设计的 i/c 界面与原创或有使用权的素材。剧情内暂停冻结演出时间，快进按指令推进，交接到打歌时仍用现有 DSP 时钟。 [分层与资源约定](ARCHITECTURE.md:52) · [打歌时钟](../Assets/Scripts/App/AudioClock.cs)
- **进度与校验**用版本化的本地剧情存档。确认解锁时一次性提交费用与状态，按脚本完成点写剧情进度，退出途中保留进度原值。加载时定位缺失的曲目、难度、段落、前置引用和素材。关键引用缺失时，节点应显示原因并允许返回。初版选用逐场校验的命令清单，保留原 GML 对照位置，便于核查时序和分支。

| 阶段 | 交付与验收 | 单人估算 |
| --- | --- | --- |
| 0. 样例与格式 | 定一个原创测试章节，含普通节点、两段对白、一个歌曲节点和一个带标志的分支。记录事件顺序和素材占位。 | 0.5–1 人日 |
| 1. 视觉小说播放器 | 名字框、逐字显示、第一次确认补全而下一次确认推进、等待、背景和立绘演出、音频、暂停和退出。测试中英文断行、暂停恢复、跳段无残留音效。 | 2–3 人日 |
| 2. 流程图与进度 | 键鼠导航、节点详情、前置与标志、一次性费用、解锁和回看。验收分支、重复解锁、重启恢复焦点、旧存档默认值和缺少资源后的返回。 | 2–3 人日 |
| 3. 打歌闭环 | 流程图调用现有 `.icc/.vsc`，难度确认后进入游玩，结算返回同一节点并按规则推进。测正常通关、失败、退出、重试、编辑器试玩以及加载失败。 | 1.5–3 人日 |

**首版合计约 6–10 人日**，按现成 i/c 可读谱面和占位素材测算。演出解释器与节点规则适合用纯 C# 测试，另用一条完整的 Windows 游玩流程验收。首版通过后，再逐项增加全屏文本、高清 CG、演出跳过、内容警告、章节回放和自定义剧集格式兼容。

### 原版章节兼容的风险和决策点

| 项目 | 评估与验证 |
| --- | --- |
| 原版谱面 | 当前安装的主表有 56 条歌曲节点定义，涉及 55 个不同曲目键。以安装目录名比对，55 个键均存在对应 `.vsb`，相同目录名均未发现 `.vsc`。工作区、便携曲库和 Steam 自定义曲库按文件夹名及元数据 `chart_id` 粗查也未命中这些键。先用一首验证可用的本地文本谱映射，再单独评估 `.vsb` 读取和格式覆盖。 |
| 同 ID 节点变体 | 以原表顺序保留候选行，用普通／Alpha 进度选定义。验收阈值前一刻、恰好达到以及存档重载。直接测试小数门槛。 |
| GML 演出与特殊房间 | 先转一段含分支和跨段演出的典型片段，记录对白确认点、BGM 起停、关键画面和返回位置。专用房间、序章特例、Memory Bank 和混合玩法各自估算。整章工期要等曲目依赖和片段转换跑通后再给。 |
| 音画、文本与素材 | 原版依赖混合帧数和毫秒计时、布局、字体、立绘、视频及富文本效果。关卡和演出内容采用原创或有使用权的资源。对照测试记录不同帧率下的等待、打字、淡变与音频交接，给旧剧集转换列出支持的指令范围。 |
