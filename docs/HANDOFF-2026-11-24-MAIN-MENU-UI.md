# 主界面 UI 交接（2026-11-24）

## 工作区与约束

- Unity 项目：`E:\infinity-creating`，继续使用当前 checkout。
- 先读根目录 `IC-AGENTS.md`。大量已有未提交改动，必须保留；不要 reset/checkout/clean，不要动 `WorkSpaceBackup`。
- 修改程序后构建至 `Build/`；测试日志/截图放 `TestArtifacts/`，结束后移出项目。只有用户明确要求发行版时才生成 zip。
- 不必每次更新交接文档；这份是用户明确要求写文档并开新对话。
- 当前任务主题是主菜单 UI。不要顺带修改 gimmick 或游玩画面。

## 用户的设计要求与纠正

1. 主菜单按钮：半透明、高斯模糊、圆角；鼠标悬停轻微放大。
2. 背景：纯黑，使用游戏内粒子效果，粒子数量少一些，颜色纯白。
3. 用户明确纠正：粒子必须用 `diamonddust`，并指出粒子在闪烁。
4. 初版错误用了自行绘制的实心菱形；后续已换成真实的空心菱形贴图。不要再换回自制实心粒子。

## 当前源码入口

| 文件 | 职责 |
| --- | --- |
| `Assets/Scripts/View/MainMenuView.cs` | 主菜单布局、键盘焦点、按钮交互和放大动画 |
| `Assets/Scripts/View/MenuAtmosphere.cs` | 黑色背景、CPU 粒子纹理、玻璃按钮材质参数 |
| `Assets/Shaders/MenuGlass.shader` | 圆角遮罩、粒子背景高斯模糊、半透明填充和边缘高亮 |
| `ProjectSettings/GraphicsSettings.asset` | Always Included Shaders 中已加入 MenuGlass |
| `Assets/Scripts/View/ModernUi.cs` | 共用字体、坐标缩放、标签与面板；其他页面仍使用原样式 |
| `Assets/Scripts/Game.cs` 的 `OnGUI` | MainMenu 状态调用 MainMenuView.Draw |
| `Assets/Scripts/Play/BackgroundParticleField.cs` | 复用的游戏粒子运动、寿命、透明度采样 |
| `Content/Play/particles/pt_diamonddust_0.png` | 当前使用的 9×9 空心菱形真实贴图 |

相关 `.meta` 已存在。MenuGlass shader GUID：`a12d649bf73f4f3d8873dd6717b9a942`。

## 当前实现细节

### 布局与按钮

- 沿用 1920×1080 设计画布，通过 ModernUi.At 缩放。
- 左侧保留标题、版本、上次游玩曲绘卡片；右侧四个按钮：继续上次游玩 / 选择歌曲 / 设置 / 退出游戏。
- 主菜单背景不再调用 ModernUi.Backdrop，改调用 MenuAtmosphere.DrawBackground。
- 上次游玩卡片调整为暗色半透明，左侧竖线改为白色。
- 按钮逻辑矩形：`(1210, 294 + i * 112, 560, 82)`。
- 悬停视觉缩放目标 `1.035`，使用 `Mathf.MoveTowards`，速度 `Time.unscaledDeltaTime * 0.22`；仅在 Repaint 推进。
- 文字仍单独清晰绘制；点击区域仍是原始矩形，没有跟随放大。
- 保留上下键、Enter、禁用继续按钮等原有行为。
- MenuGlass：圆角半径为实际屏幕像素 19；9×9 Gaussian 采样，仅模糊粒子纹理；填充 RGB `(0.11, 0.13, 0.16)`、正常 alpha `0.79`、禁用 `0.45`。当前不是通用的整屏背景模糊。

### 粒子

- 使用固定 `480×270` RGBA32 CPU 纹理，双线性采样，最高约 30Hz 上传。
- `now = Time.unscaledTime * 1000 + 2000`，复用 BackgroundParticleField.TrySample，Weak 档，每次一个粒子。
- 当前循环从 `FirstLiveEmission` 开始，`emission += 3`，以降低密度。
- 只使用 `pt_diamonddust_0.png` 的 alpha，将 RGB 固定为 255；没有依次播放 0..3 帧。
- 淡入 `Clamp01(AgeTicks / 12)`；当前 opacity 为 `Sqrt(sample.Alpha) * fadeIn`。
- 同位置重叠取较大 alpha；缺贴图才生成 9×9 空心菱形 fallback。
- CPU 写入时粒子中心取整；屏幕上看到的大小由固定纹理放大决定。

## 验证完成到哪里

- 两轮 UI 修改及 diamond dust 修正均构建成功，最新日志显示 `build Succeeded`、`errors=0`。
- 最新运行产物为 `Build/InfinityCreating.exe`，贴图已随 Content/Play 复制。
- Computer Use 看到了主菜单的纯黑背景、圆角按钮和真实空心菱形贴图；也看到了按钮背后模糊的粒子。
- 最后一次修改是把粒子 opacity 从 `sample.Alpha * fadeIn * 0.72` 改为 `Sqrt(sample.Alpha) * fadeIn`，随后构建成功；这次亮度微调后没有再次查看实机。
- 没有录像或逐帧验证证明“闪烁彻底消失”；之前回复中的确定表述超过了实际验证范围。
- 没有专项验证悬停动画和所有按钮点击，也没有做多分辨率 UI 验证。
- `git diff --check` 通过。
- 日志已经移至 `%LOCALAPPDATA%\Temp\ic-menu-validation-20261123` 和 `%LOCALAPPDATA%\Temp\ic-menu-dust-validation-20261123`；项目中 `TestArtifacts/` 已移出。没有生成发行 zip。

## 下一轮最值得检查的问题

用户尚未对 diamond dust 修正后的版本给出反馈，不要把下面项目视为用户已要求的新功能；先确认当前状态，再按用户下一条指令做。

1. **闪烁可能仍有明确根因**：粒子循环从不断变化的 `first` 开始，每次 `+=3`。当 first 增加 1，所选 emission 的模 3 分组会整体改变，仍存活的粒子可能被整批替换。淡入淡出不能根治这一点。若继续修复，应按绝对 emission ID 稳定抽样（例如固定余数筛选），并检查边界出生/消亡连续性。
2. 30Hz CPU 更新和粒子位置取整可能产生跳动，应与“亮度闪烁”区分。必要时直接在 GPU/RT 绘制真实贴图，保留浮点运动。
3. 当前只用 frame 0，未复刻游戏内四种尺寸的随机选择；若用户要求更贴近游戏，应按真实粒子帧/尺寸规则处理，不能用实心图案替代。
4. 当前玻璃模糊在透明纹理上直接采样 RGB，没有预乘 alpha；透明区 RGB 与不透明区 RGB 的插值可能影响模糊观感，后续应检查实际效果。
5. MenuAtmosphere 当前长期持有 Texture2D/Material，没有 Dispose 生命周期；若增加重建或动态切换，注意资源释放。

## 构建方式

```powershell
& 'D:/unities/editors/63LTS/Editor/Unity.exe' -batchmode -quit `
  -projectPath 'E:/infinity-creating' `
  -executeMethod InfinityCreating.EditorTools.BuildScript.Build `
  -logFile 'E:/infinity-creating/TestArtifacts/menu-build.log'
```

先创建 TestArtifacts。Unity 可能由启动进程异步运行，应等日志中 Succeeded/退出码确认，不要只看启动命令返回。

UI 验证优先遵循 computer-use 技能，用现有 @oai/sky、node_repl 流程。不要用隐藏窗口截图作为画面验收：之前隐藏启动时得到过全黑图。

## 历史旁支

本对话此前还重写过 fx_film；代码与诊断位于 FxFilm.shader、FilmDiagnostics.cs、ProxyCompositeView 等，已构建并保留。它不是这轮 UI 后续工作的范围，不要在 UI 调整中回滚。
