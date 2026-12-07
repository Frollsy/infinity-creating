# 新会话提示词（复制粘贴用）

以下整段直接贴进新对话即可。已按当前仓库状态写好，不需要再补充上下文。

---

你在 `E:\infinity-creating` 工作：把 Vivid Stasis 的自定义谱面播放器移植到 Unity 6（`D:\unities\editors\63LTS\Editor\Unity.exe`，Unity 6000.3.28f1）。仓库已公开（MIT），当前版本 **1.3.1**，工作树在 1.3.1 发布之后又落了 glow/posterize 顺序的改动。

开工前先读这四份，不要凭记忆改代码：
- `docs/ARCHITECTURE.md`（分层硬规则）
- `docs/HANDOFF-2026-12-07-PUBLIC.md`（当前状态、已知问题、坑）
- `docs/GIMMICK.md`（gmk 语义表、命中锚点）
- `RELEASE-README.md`（已发布内容）

硬规则：
1. `Play/`、`Chart/`、`App/` 是纯 C#，不许 `using UnityEngine`；Unity 只在 `View/` 和 `Game.cs`。
2. 单一时间源；gmk 用 `GimmickTimeMs`，渲染用 `VisualTimeMs`。
3. 美术一律经 `SkinProvider` 从外部 `Content/` 取，缺素材必须回退程序化图形，不能崩。
4. 新系统必须在 `Assets/Editor/ChartTests.cs` 加纯 C# 断言，`RunAll` 返回 `failed=0`。
5. 不自动 commit / push，除非我明确要求。
6. 新增 gmk 只写 `docs/GIMMICK.md` + `RELEASE-README.md`，不写进 `000ui-better.txt`。

验证命令（照抄）：
```powershell
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -nographics -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile "$env:TEMP\build.log"

& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile "$env:TEMP\tests.log"
```
（测试**不能**加 `-nographics`，否则 `CheckGimmickSine` 会假失败。）

截图验证：`Build\InfinityCreating.exe -song <FolderRel> -difficulty <D> -autostart -autoplay -captureAt <ms> -capturePath <png> -logFile <log>`；要看 glow/后处理效果，先把 `Content\` 复制进发布目录，否则是占位美术。

当前待办（按优先级）：
1. 发 **1.3.2**：`BuildInfo.Version` 改 `1.3.2`，`RELEASE-README.md` 补 posterize 顺序改动，跑 `ReleaseBuildScript.BuildRelease`，冒烟测试后给 zip + SHA。
2. 核对 posterize 的量化语义：IC 是 `floor(c*levels+0.5)/levels`，用 `levels = 2/4/8/32` 的对照谱和原版同帧比，确认是否差半档。
3. HUD 与后处理分离（现在 posterize/glow 都会吃到 world-space HUD）；glow 源分辨率是否跟随 `set_resolution`。
4. 暂缓不做：`000ui-better.txt` 第 5 条、第 3 条尾巴（DF COUNTDOWN、stopmotion 连击）。

坑：不要用 `Get-Content`/`Set-Content` 读写含中文的 `.cs`（GBK 往返会毁文件），用编辑工具或 `[System.IO.File]::WriteAllText(..., New-Object System.Text.UTF8Encoding($false))`；跑完真机验证要清掉 `Charts/` 里的探针谱，并核对 `Build/Save/InfinityCreating.json` 没被改写。

先跑一遍 build + `RunAll` 确认基线（应为 70 套 `failed=0`），然后告诉我你打算从待办第几条开始。
