# 交接文档 · 2026-12-07 · 公开仓库后的状态

> 给下一个会话（或接手的人）。读完这份 + `docs/ARCHITECTURE.md` + `docs/GIMMICK.md` 就能开工。
> 本文只写「现在的真实状态」和「坑」，不重复已过时的历史 handoff。

## 1. 一句话状态

**版本 1.3.1**，仓库已公开（MIT，`github.com/Frollsy/infinity-creating`），
工作树 = 已发布包 **之后**又落了 glow / posterize 顺序的两轮改动；
70 套纯 C# 断言全绿（`TestReport.txt`），`Build/InfinityCreating-1.3.1-win64.zip` 仍是 1.3.1 的内容。

## 2. 仓库与版权卫生（别再破坏它）

- `LICENSE` = MIT（`Copyright (c) 2026 Frollsy`），`NOTICE.md` 声明只发源码。
- **不入库**：`Content/`（原版美术/字体）、`refs/`、`tools/`、`vivid_dump/`、`WorkSpaceBackup/`、`examples/`、`Charts/`、`/Content/` 全部在 `.gitignore`；这些目录只在本地存在，缺了游戏就跑不起来。
- 历史已被重写两次（清素材 + 邮箱改 noreply），**不要 `git push --force` 之外的方式回滚**；清洗前完整历史在 `D:\infinity-creating-pre-scrub-20261207-1817.bundle`（本地备份，别上传）。
- 提交邮箱已统一 `259778007+Frollsy@users.noreply.github.com`，仓库本地 `user.email` 也设成了它；新增提交前确认 `git config user.email`。
- 文档里**不要**再写反编译产物路径、GML 代码块、`data.win` 导出步骤、原版截图链接。

## 3. 构建 / 测试 / 发布（三件套）

```powershell
# 编译（产出 Build/InfinityCreating.exe + Managed/*.dll）
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -nographics `
  -projectPath 'E:\infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile "$env:TEMP\build.log"

# 全量断言（必须带 GPU，不能 -nographics，否则 CheckGimmickSine 会假失败）
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'E:\infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile "$env:TEMP\tests.log"
# 结果写 TestReport.txt，看 "failed=0" 的套数与 "failed=[1-9]"

# 发布（版本号取 BuildInfo.Version；产出 Build/InfinityCreating-<ver>-win64.zip 并更新 SHA256SUMS.txt）
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -nographics `
  -projectPath 'E:\infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.ReleaseBuildScript.BuildRelease -logFile "$env:TEMP\release.log"
```

- 截图验证（自动退出，不需要 UI 点击）：
  `Build\InfinityCreating.exe -song <FolderRel> -difficulty <D> -autostart -autoplay -captureAt <ms> -capturePath <png> -logFile <log>`
- 发光/后处理验证时要 **复制 `Content/` 进发布目录**，否则只有占位美术（`skin = Auto` 会回退）。
- 跑完真机验证后：删除 `Charts/` 里的探针谱（只留 `README.txt`），并核对 `Build/Save/InfinityCreating.json`
  是否被改写（正确哈希 `D237FB58A500D8D50AD55A9CB4B1D42DC2F06BE6265DF14B1CDE09BC82BFA65D`）。

## 4. 当前代码状态（1.3.1 之后的新增）

已进仓库、已测过：

- 双曲库来源（便携 `Charts/` + Steam `Custom Songs`）+ `.icc` 扩展名优先。
- 选曲预览 `preview.ogg`、延迟校准（设置 → 游玩 → 偏移矫正）。
- `angelstar_checker_col`、`fieldrot` / `fieldrotind0..6` / `fieldrotgroupN`（绕判定线中点、正值顺时针、轨道+组累加）。
- 命中特效统一锚点：`Play/NoteFieldGeometry.TryJudgeAnchor`（x 跟音符判定时 distance，y 取零误差位置 `Y(0)`，再套 fieldrot）。
- `set_resolution`（`Play/GimmickResolution` + `ProxyCompositeView.SetResolutionScale`，默认 1 = 1280×720，1..8）。
- **GLOW / POSTERIZE 两轮实验的最终状态**（重要，别再反复）：
  - `fx_glow` 保持原实现的「screen + LiftGlow + intensity^0.55 + 加权 pass」——曾改成原版的 `bm_max + 线性`，观感反而更差，**已整体回退**，`git diff HEAD` 对 `FxGlow.shader`/`GimmickGlow.cs` 为空。
  - `fx_posterize` 从「glow 之前」挪到 **glow 之后**（`ProxyCompositeView.ApplyFinalPosterize`，`roomFilterSurfaces` 第三通道），理由是色阶会被 glow 冲掉。
  - 因此 `fx_posterize` 现在作用于**整帧（含 HUD）**；原版是层 FX、HUD 不参与。

## 5. 已知问题 / 下一步优先级

1. **发 1.3.2**：`Build/InfinityCreating-1.3.1-win64.zip` 是 glow/posterize 改动之前的包，树已领先。发版前把 `BuildInfo.Version` 提到 `1.3.2`、`RELEASE-README.md` 补 changelog（posterize 顺序）再跑 `BuildRelease`。
2. **posterize 语义核对**：IC 用 `floor(c*levels+0.5)/levels`，GM 内置 Posterize 的着色器不在可分发范围里，无法逐行比对；建议用 `levels = 2/4/8/32` 的对照谱与原版同帧比较，确认是否差半档。
3. **HUD 与后处理分离**：目前 posterize/glow 都会吃到 world-space HUD（`HudSpriteView` 在 capture 里）。彻底对齐原版需要把 HUD 放到独立层 + 单独相机（曾实现过一次又回退，代码在备份历史里）。
4. **glow 源分辨率**：固定 320×180，不跟 `set_resolution`；原版跟随 `application_surface`（`maximize_resolution` 时更细）。
5. **暂缓项**（用户明确说不做）：清单第 5 条（菜单/选曲 FPS）、第 3 条尾巴（DF COUNTDOWN、stopmotion 连击）。
6. 新增 gmk 只写 `docs/GIMMICK.md` + `RELEASE-README.md`，**不再写进 `000ui-better.txt`**。

## 6. 工程不变量（改代码前先读 `docs/ARCHITECTURE.md`）

- `Play/`、`Chart/`、`App/` 是纯 C#，**不许 `using UnityEngine`**；Unity 只在 `View/` 和 `Game.cs`。
- 单一时间源（`AudioClock`），gmk 时间轴用 `GimmickTimeMs`，渲染用 `VisualTimeMs`。
- 所有美术经 `SkinProvider` 从外部 `Content/` 取；缺素材必须回退过程序化图形，不能崩。
- 每个新系统都要在 `Assets/Editor/ChartTests.cs` 里加纯 C# 断言（返回 `failed=0`）。
- 不自动 commit/push，除非用户明确要求。

## 7. 已知的 PowerShell 坑

- **绝不用** `Get-Content`/`Set-Content` 读写含中文的 `.cs`（GBK 往返会毁文件）；用编辑工具或
  `[System.IO.File]::WriteAllText(path, text, (New-Object System.Text.UTF8Encoding($false)))`。
- 写 `.py` 辅助脚本也要用 UTF8 写文件，否则中文正则会被 `?` 破坏（清洗文档时踩过）。
- `git filter-branch` 会把「被剔除路径」的已跟踪文件从工作区删掉；跑之前先 `git bundle create` 备份（已踩过一次，靠 bundle 恢复）。

## 8. 关键文件索引

| 关注点 | 文件 |
| --- | --- |
| 版本号 | `Assets/Scripts/App/BuildInfo.cs` |
| 音符运动/旋转 | `Assets/Scripts/Play/NoteMotion.cs`、`NoteFieldGeometry.cs`、`NoteFieldRotation.cs` |
| 分辨率倍率 | `Assets/Scripts/Play/GimmickResolution.cs` |
| 后处理/合成/glow | `Assets/Scripts/View/ProxyCompositeView.cs`、`Assets/Shaders/ProxyPostProcess.shader`、`FxGlow.shader`、`RoomFilters.shader` |
| gmk 语义表 | `docs/GIMMICK.md`（5.1 扩展表、5.2 命中锚点） |
| 分层规范 | `docs/ARCHITECTURE.md` |
| 发行说明 | `RELEASE-README.md`（当前标题 1.3.1） |
| 断言套件 | `Assets/Editor/ChartTests.cs`（70 套，`RunAll`） |
