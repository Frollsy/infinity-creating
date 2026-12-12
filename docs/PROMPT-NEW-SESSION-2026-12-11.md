# 新会话开场（直接整段粘贴）

---

你在 `E:\infinity-creating` 工作：把 Vivid Stasis 的自定义谱面播放器移植到 Unity 6
（`D:\unities\editors\63LTS\Editor\Unity.exe`，6000.3.28f1）。仓库公开（MIT），当前版本 **1.4.1**，
`main` 在 `9792d9a`，工作树干净，`v1.4.1` 已发布。

开工前读这两份，不要凭记忆改代码：
- `docs/HANDOFF-2026-12-11-1.4.md`（现状、代码地图、坑）
- `docs/ARCHITECTURE.md`（分层硬规则）

硬规则：
1. `Play/`、`Chart/`、`App/` 是纯 C#，不许 `using UnityEngine`；Unity 只在 `View/`、`Audio/`、`Game.cs`。
2. 单一时间源：gmk 用 `GimmickTimeMs`，渲染用 `VisualTimeMs`，判定按时间窗。
3. 美术经 `SkinProvider` 从外部 `Content/` 取，缺素材回退程序化图形，不能崩。
4. 新系统必须在 `Assets/Editor/ChartTests.cs` 加纯 C# 断言，`RunAll` 要 `failed=0`（当前 75 套）。
5. 不 commit / push，除非我明确要求。
6. 新增 gmk 只写 `docs/GIMMICK.md` + `RELEASE-README.md`。
7. **内置制谱器（`Game.ChartEditor.cs`、`ChartEditorView*`、`ChartDocument.cs`）不要动**，除非我明确要求。
8. 摄像机 `cam*` 已经回退，不要再加回来。

验证（照抄）：
```powershell
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -nographics -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.BuildScript.Build -logFile "$env:TEMP\build.log"
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile "$env:TEMP\tests.log"
```
测试**不能**加 `-nographics`（否则 `CheckGimmickSine` 假失败）。

先跑 build + `RunAll` 确认基线，然后等我说任务。

---

## 只贴任务时的最短版

如果新对话里你已经把上面贴过，之后每条任务可以只写：

```
基线：build 0 error、RunAll 75/75。任务：<一句话>。验收：<可测的东西>。做完先别提交。
```
