# Gimmick 还原交接（2026-11-27）

## 本轮目标

用户要求另开 gimmick 对话并完成下一步还原。下一项选 `fx_underwater`：本次检索 Assets/Scripts 与 Assets/Shaders，没有 underwater/posterize 实现命中。旧语料盘点中 underwater 覆盖较广；旧统计已过时，实施前重新确认当前语料参数与实现缺口。

这是执行任务，不只是只读接手：完成原版核对、实现、必要验证、构建到 Build，并在结果中提供 Build 文件夹链接。

## 先读与约束

- 项目为 `E:\infinity-creating`，使用当前 checkout。先读 `IC-AGENTS.md`、`docs/HANDOFF-2026-11-23-WFLASH-COVER.md`，需要背景时读 `docs/HANDOFF-2026-11-17.md`。
- 适用的 create-vml-vsml-mods 技能中读取原版核对/踩坑参考；本项目是 Unity 还原，不是修改或重新打包原游戏模组，不要机械执行 VSML 发布流程。
- 大量现有未提交改动必须保留；禁止 reset --hard、checkout -- .、clean -fd；不动 WorkSpaceBackup。
- 用户明确暂缓：set_resolution、chorus_greenleft_overlay、VSP/VSV。
- 优先 obj_custom_gimmick；只完成 underwater，不顺带实现其他效果或改主菜单 UI。
- 修改后构建到 Build；日志/截图放 TestArtifacts，结束后清理或移出项目；不生成发行 zip。

## 已完成与重要保护项

- wflash、cover1/2/3、static 已完成。cover1 对应 sp_cover4_0。
- fx_colorise 和 fx_hue_hue / fx_hue_saturation 已接入。
- fx_glow 保留已调校的非线性强度与 screen 合成，不改回 raw 线性或 max 合成。
- 蒙版星继续逐片元采样 jacket；不能设置 SpriteRenderer.sharedMaterial = null。

## 本对话完成的 fx_film 重写

上一版是近似画法，已经换成从原游戏 原版游戏数据 导出的 `_filter_old_film_shader`（Xor Old Film）的算法。

- `Assets/Shaders/FxFilm.shader`：独立电影滤镜。
- `Assets/Scripts/View/ProxyCompositeView.cs`：房间滤镜先作用于 capture，再进行 proxy 裁切/变换和 custom main shader；有 filmCapture / filmBackground / compositionSource。
- `Assets/Scripts/Play/ProxyPostProcessSettings.cs`：FilmEnabled、HasVisibleEffect、HasMainEffect 分开；仅 film 时绕过 custom main，避免后者的 320 像素边缘夹取等处理。
- `Assets/Scripts/View/SkinProvider.cs`：FilmNoise 加载 `Content/Play/_filter_old_film_texture_0.png`，64×64，Repeat + Bilinear，独立于 sp_noise2 噪声。
- `Assets/Editor/FilmDiagnostics.cs`：GPU/CPU 参考对照，以及开关、无 proxy 触发等诊断；Run / BuildValidated 入口。
- GraphicsSettings 已加入 FxFilm shader，避免打包裁掉。
- 原版房间参数：flicker intensity=0.1、speed=4.25、jitter=3、saturation=1、speck=0.25、bar scale=0.1、speed=21.25、frequency=11、ring intensity=0。两项 speed 在效果定义 JSON 中有 convertValueToTimeModulated=1.0。原版默认 application_surface=320×180，当前保持该效果尺度，同时保留 i/c 高分辨率画面。
- 上次 1152 个 GPU 像素对照通过，最大误差约 0.00452，实机确认画面，构建 errors=0。
- 不能把电影效果退回亮噪点、横向扫描条纹或单轴抖动的近似算法。

## 原版资料与工具

- 必须参照：`E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2\documents\Custom Gimmick说明.md`。
- 模组目录内 codes/shaders 及原版 笔记：`E:\customstories\笔记_v2\CodeEntries`。
- 原游戏数据：`D:\Steam\steamapps\common\vividstasis\原版游戏数据`。
- 原生 VSM 说明：`E:\plain-vivid-launcher\dist\mods\Custom Songs Mod 3.4.1\文档\vsm格式说明.md`。
- 谱面语料：`D:\Steam\steamapps\common\vividstasis\Custom Songs`。
- Self 是允许随意修改的测试谱，但测试后应恢复原始内容。
- Data.Sprites 可能含 null 条目，遍历要用 `spr?.Name?.Content`。
- 原生滤镜实际效果还依赖房间参数、效果定义 JSON、纹理与绘制顺序，不能仅凭名字和默认值近似。

## 建议执行顺序

1. 核对当前 underwater 名称、文档、原版实现，扫描语料实际参数；确认是自定义 shader 还是 GameMaker 内建层。
2. 如为内建层，提取 shader、纹理、房间参数及 time-modulation 元数据；参照 film 的独立 pass 和层顺序方式接入，但以 underwater 自身原版顺序为准。
3. 验证开关/插值语义、默认值、无 proxy 与有 proxy、与已有颜色/film/glow 的叠加顺序，采用有意义的专项检查与实机代表画面。
4. 构建、检查 C#/shader 错误，清理测试产物，回复改了什么、验证程度、Build 链接。

构建：

```powershell
& 'D:/unities/editors/63LTS/Editor/Unity.exe' -batchmode -quit `
  -projectPath 'E:/infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.BuildScript.Build `
  -logFile 'E:/infinity-creating/TestArtifacts/underwater-build.log'
```

先创建 TestArtifacts。Unity 启动命令可能先返回，要检查日志中的 Succeeded/errors 和进程结束。

实机优先 computer-use 技能。隐藏启动游戏曾导致截图全黑，不可据此判断 shader 失败；必要时用可见游戏窗口或内置 capture 参数。最新 computer-use 技能路径以当前技能目录为准。

## UI 旁支

主菜单 UI 由另一个对话接手，资料为 `docs/HANDOFF-2026-11-24-MAIN-MENU-UI.md`。MenuAtmosphere/MenuGlass/MainMenuView 等已有改动不要覆盖或回滚。本任务不处理 UI 粒子闪烁。
