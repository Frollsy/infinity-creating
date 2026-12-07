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
