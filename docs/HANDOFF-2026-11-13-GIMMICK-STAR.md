# Infinity/Creating 交接文档：Custom Gimmick Star，2026-11-13

> 新会话先读根目录 `IC-AGENTS.md`，再读
> `docs/HANDOFF-2026-11-13.md` 和本文。
>
> 本文是最新交接。`HANDOFF-2026-11-13.md` 的“推荐下一步”已经部分过时：
> checker、slash、DF grid/sideline、star 已完成，不要重复实现。

## 1. 当前状态

- 项目：`E:\infinity-creating`
- Unity：`6000.3.28f1`，revision `8f082d2fe476`
- 编辑器：`D:\unities\editors\63LTS\Editor\Unity.exe`
- 分支：`main`
- HEAD：`275b197`
- 工作树有大量未提交修改；`WorkSpaceBackup/` 未跟踪

继续前先执行：

```powershell
cd E:\infinity-creating
git status --short --branch
git diff --stat
Get-Content IC-AGENTS.md
```

禁止运行：

```text
git reset --hard
git checkout -- .
git clean -fd
```

不要把现有未提交修改当成可以重写的临时文件。文件编辑继续使用 `apply_patch`。

## 2. 最新构建

开发构建：

```text
E:\infinity-creating\Build\InfinityCreating.exe
E:\infinity-creating\Build\InfinityCreating_Data\Managed\Assembly-CSharp.dll
```

最近构建值：

```text
InfinityCreating.exe                         667136 bytes
InfinityCreating_Data\Managed\Assembly-CSharp.dll  264704 bytes
Assembly-CSharp.dll SHA-256
40478F825FFFF396BB1CBD0F5E53E578B6313FC5407F4E2076F89A36AEE0D4E8
```

Unity 增量构建可能保留旧的 player `.exe` 时间戳，只更新
`InfinityCreating_Data` 和 `Assembly-CSharp.dll`。判断构建是否更新时看 DLL 时间和日志，
不要只看 `.exe` 时间。

构建命令：

```powershell
New-Item -ItemType Directory -Force -Path 'E:\infinity-creating\TestArtifacts' |
  Out-Null

& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'E:\infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.BuildScript.Build `
  -logFile 'E:\infinity-creating\TestArtifacts\build.log'
```

不要生成 release zip，除非用户明确要求。

## 3. 最近完成的 Custom Gimmick 组

以下功能已经接入 `obj_custom_gimmick` 路径并有自动测试：

- `angelstar_checker_set`、checker mode/alpha/颜色。
- `lr_slash`、`slash_anycol`、`set_slash_col`。
- `df_grid_*`、`df_sideline`、DF side burst。
- `active_startrans` 蒙版星。
- `active_starchgcol` HSV 渐变星。
- `starspawner_timer`、`starspd_low/high/multiplier`。
- `startrans_alpha`、`starchgcol_alpha`。
- `starchgcol_up_rgb/down_rgb`。
- `uialpha` 与 autoplay 图标独立控制。

关键文件：

```text
Assets/Scripts/Play/GimmickChecker.cs
Assets/Scripts/View/GimmickCheckerLayer.cs
Assets/Scripts/Play/SlashGimmick.cs
Assets/Scripts/View/GimmickSlashLayer.cs
Assets/Scripts/Play/DistortedFateGimmick.cs
Assets/Scripts/View/GimmickDfLayer.cs
Assets/Scripts/Play/StarGimmick.cs
Assets/Scripts/View/GimmickStarLayer.cs
Assets/Scripts/View/SkinProvider.cs
Assets/Editor/ChartTests.cs
```

资源和 shader：

```text
Content/Play/sp_angelstar_checker_0.png
Content/Play/sp_angelstar_checker_1.png
Content/Play/sp_angelstar_checker_2.png
Content/Play/sp_df_grid_0.png
Content/Play/sp_df_sideline_0.png
Content/Play/sp_sk_star_0.png
Content/Play/sp_sk_star_1.png
Content/Play/sp_sk_star_2.png
Content/Play/sp_sk_star_3.png
Assets/Shaders/BackgroundJacketMask.shader
```

## 4. 蒙版星最终实现（重点）

### 4.1 正确行为

`active_startrans` 蒙版星的颜色必须与 background particle 一样：

```text
星形贴图 alpha
× jacket 在屏幕对应位置的 RGBA
× star.Alpha
```

颜色必须在单颗星内部逐像素变化。不能只按星星中心取一次颜色后设置整颗
`SpriteRenderer.color`，否则整颗星是纯色。

### 4.2 当前实现

`GimmickStarLayer` 复用：

```text
InfinityCreating/BackgroundJacketMask
```

原理：

```text
SpriteRenderer 把 sp_sk_star 绑定到 _MainTex
材质把 ReadableJacket 绑定到 _JacketTex
shader 用世界坐标 x/320、y/180 逐片元采样 jacket
```

材质更新点在 `GimmickStarLayer.UpdateJacketTexture()`：

```csharp
maskJacketMaterial.SetTexture("_JacketTex",
    jacketTexture != null ? jacketTexture : Texture2D.whiteTexture);
```

蒙版星绘制时 `SpriteRenderer.color` 的 RGB 固定为白色，只保留 `star.Alpha`。
真正的 jacket RGB 由 shader 决定。

渐变星 `active_starchgcol` 仍使用默认 SpriteRenderer 材质和
`StarGimmick.GradientColor()` 的 HSV 插值，不能挂 jacket mask 材质。

`GimmickStarLayer.SampleJacketAt()` 保留用于自动测试和 shader 缺失时的降级，
不是正常渲染路径。看到整颗星纯色时，先检查蒙版星是否误用了这条 CPU tint 路径。

### 4.3 必须避免的坑

不要设置：

```csharp
star.Renderer.sharedMaterial = null;
```

这会让 SpriteRenderer 失去默认 sprite 材质，实机表现为标准洋红方块。

也不要：

- 给蒙版星设置 CPU 算出的整星颜色 tint；
- 把渐变星也切到 jacket mask material；
- 用 SpriteRenderer `MaterialPropertyBlock` 覆盖 `_MainTex`；
- 删除/改名 `BackgroundJacketMask.shader` 而不更新材质查找。

之前已经遇到两次错误路径：

1. 自定义 star shader 绑定失败，实机洋红方块。
2. CPU 单点采样修掉了洋红，但整颗星变成纯色。

最终版本复用已验证的 particle shader，才同时满足“星形轮廓、不洋红、单颗星内部渐变”。

### 4.4 图层

```text
MaskedStars      priority -749，background-only proxy pass 包含
GradientStars    priority -101，只在前景 gameplay pass 绘制
```

不要调整成与 background particle 或 Angelstar checker 冲突的层级。

## 5. 自动验证

完整回归：

```powershell
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'E:\infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll `
  -logFile 'E:\infinity-creating\TestArtifacts\tests.log'
```

最近结果：

```text
songs=120
oracle rows=137
parsed=150 parseErrors=0 compared=137 mismatches=0

GIMMICK STAR instant=True gradient=True timing=True layers=True
spawned=True cleared=True jacket-ready=True jacket-shader=True jacket-sample=True
gimmick star checks failed=0

VSM CORPUS files=73 events=132756 failures=0
NOTE MOTION CORPUS files=62 source-events=22449 samples=140296 failures=0
VSP CORPUS files=14 images=1631 source-events=52183 samples=160109 failures=0
TEXT corpus files=150 tracks=150 warnings=2 errors=0
```

四张自动播放探针均为：

```text
score=1010000.0 perfect=True
```

`jacket-sample=True` 使用临时 2x2 jacket 检查四角 RGB 与
`(x/320, (180-y)/180)` 映射。`jacket-shader=True` 检查 mask material 存在。

两条 text corpus warning 仍是谱面文件自身缺逗号，不是解析器回归。

## 6. 实机截图方式

IC 规范优先 computer-use。不过本会话暴露的 `node_repl` 报：

```text
failed to read Node version (status exit code: 1)
```

当时无法执行基础 `nodeRepl` 或 `@oai/sky`，因此回退到游戏自带截图参数：

```powershell
Build\InfinityCreating.exe `
  -song "Self" `
  -difficulty "ENCORE" `
  -autostart `
  -captureAt 10000 `
  -capturePath "E:\infinity-creating\TestArtifacts\star.png" `
  -logFile "E:\infinity-creating\TestArtifacts\star.log"
```

新会话先尝试 computer-use。只有它仍不可用时才使用上述参数。

## 7. `Self/ENCORE.vsm`

`D:\Steam\steamapps\common\vividstasis\Custom Songs\Self` 是纯测试谱，允许改 VSM。

最近视觉测试后已恢复原测试内容。当前 star 行：

```text
0,0,linear,100,100,starspawner_timer,-1
0,0,linear,1,1,active_starchgcol,-1
0,0,linear,1,1,starchgcol_alpha,-1
0,0,linear,_,2039347,starchgcol_up_rgb,-1
```

文件共 40 行，其他 slash、DF、episode、firework 测试行已保留。

如果为视觉测试临时改成：

```text
high density mask-only
```

或：

```text
gradient-only
```

测试完必须恢复。不要留下 `starspd_low/high/multiplier`、
`active_startrans` 或仅用于测试的低 `starspawner_timer`。

## 8. 尚未实现的高价值项

以下名称在当前 `Assets/Scripts` 中仍没有实际渲染实现：

- `sc_firework` / `sc_firework_color`
- `chorus_greenleft_overlay`
- `lr_sides_blue/red`
- `lr_sides_rev_blue/red`
- `recolor`
- `unraveling_sidething`
- `astellion_sidething`
- `apocalypse_sidething` / 谱面中也有拼写错误 `apocalpyse_sidething`
- `plaudite_pburst`

`fish` 已通过 `ProxyPostProcessSettings` 的 custom/ram 后处理接入，不要重复实现。

`.vsv warpedTime` 和 VSP `imgskew*` 仍未完成，但它们不是当前 star/checker 路径。

## 9. 新会话建议的下一步

按当前进度，下一个建议目标是 `sc_firework`：

1. 先从原版 笔记 和 Custom Gimmicks 1.14.2 的 GML 查清
   `sc_firework`、`sc_firework_color` 的生成、粒子生命周期和图层。
2. 统计全量 `.vsm` 的调用谱面和参数范围。
3. 在 `Self/ENCORE.vsm` 隔离一组 firework-only 测试。
4. 优先复用现有 `HitParticles` / star particle 的确定性采样方式，避免高帧率下累积误差。
5. 实机验证颜色、覆盖层、背景 particle 覆盖关系和帧率。

如果用户直接指定 `chorus_*`、`lr_sides_*` 或主题专用 `*_sidething`，以用户指定为准。

不要在没查原版 GML 前猜 `sc_firework` 的重复次数、速度或颜色通道语义。

## 10. 测试文件纪律

- 截图、日志、`TestReport.txt` 只放 `TestArtifacts/`。
- 不能放进 `Build/`。
- 工作结束时清理。删除受阻时移动到：

```text
C:\Users\Administrator\AppData\Local\Temp\ic-checker-cleanup-20261113\
```

- 本轮测试产物已经移出工作区，`TestArtifacts/` 和 `TestReport.txt` 当前不存在。

## 11. 新会话开场提示

```text
先读 IC-AGENTS.md、docs/HANDOFF-2026-11-13.md
和 docs/HANDOFF-2026-11-13-GIMMICK-STAR.md。

当前使用 Unity 6000.3.28f1，工作树大量未提交，不要 reset/checkout/clean。
star/checker/slash/DF 已完成，下一项按建议做 sc_firework。
蒙版星必须逐片元采样 jacket，不能再改成整颗星单色 tint；
不要设置 SpriteRenderer.sharedMaterial = null。
```
