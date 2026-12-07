# 新会话启动 Prompt（2026-12-04）

把下面整段（含代码块内全部内容）粘到新会话的第一条消息里，然后在末尾追加你这次想做的条目。

---

```text
你接手一个已在进行中的 Unity 项目，工作名沿用「小码酱」。用简体中文回复，直接给成品，
不要寒暄、不要复述我的问题才动手、不要问「要不要我继续」。

## 项目
把 Vivid Stasis 的自定义谱播放器移植到 Unity：E:\infinity-creating
- Unity 6000.3.28f1，编辑器 D:\unities\editors\63LTS\Editor\Unity.exe
- 曲库 D:\Steam\steamapps\common\vividstasis\Custom Songs（ChartLibrary.DefaultRoot）
- 版本 1.2.0（App/BuildInfo.cs）；HEAD 814afca；工作区有大量未提交改动，不要 commit/push
- 需求总清单：仓库根 000ui-better.txt（9 条）

## 先读这两份
1. docs/HANDOFF-2026-12-04-UI-PARITY.md —— 本轮（特效偏移 + 六维面板）的改动、验证与坑
2. docs/ARCHITECTURE.md 与 docs/GIMMICK.md —— 分层原则与 gmk 字段语义

## 必跑命令
$U = 'D:\unities\editors\63LTS\Editor\Unity.exe'
$P = 'E:\infinity-creating'

# 编译
& $U -batchmode -quit -nographics -projectPath $P `
     -executeMethod InfinityCreating.EditorTools.BuildScript.Build `
     -logFile "$env:TEMP\build.log"
# 成功看：build Succeeded size=... errors=0

# 全量回归（不要加 -nographics，否则 proxy sine 假失败）
& $U -batchmode -quit -projectPath $P `
     -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll `
     -logFile "$env:TEMP\tests.log"
# 结果看仓库根 TestReport.txt，基线：64 套 failed=0

## 硬性约束（踩过的坑）
1. 不要用 PowerShell 的 Get-Content/Set-Content 写含中文的 .cs：会按 GBK 往返，中文变乱码、
   还会吃掉闭合引号。只用 edit/write 工具或 Python(UTF-8) 改代码，改完 grep 一次中文还在不在。
2. 测试必须带显卡跑；-nographics 下 CheckGimmickSine 会假失败。
3. Content/ 是美术输入永不入库；Build/、TestArtifacts/ 是产物。
4. Build/Save/InfinityCreating.json 是本地存档，调试时改过 lastSong/lastDifficulty 要复原
   （现为 Self / ENCORE）。
5. 批量改动前先 git status：工作区有整轮的未提交内容，git checkout 会毁掉。
6. 验证界面用 Windows COM 工具（mcp__wincu__windows_computer_use_*）：list_windows 拿 hwnd，
   再 screenshot / keypress / activate_window。IC 主菜单：↓ 选条目、Enter 进入。

## 当前进度（000ui-better.txt 九条）
已完成：1 特效偏移、2 暂停/结算/FC-AC 覆盖、3 连击内容+判定统计+评级预估、4 指示灯/autoplay 位置/
combo dust、6 底部信息栏+exscore+escape、7 选曲六维
未完成：
- 5 主菜单/选曲界面 FPS（未开始，先量后改）
- 8 选曲 preview.ogg 预览（没做；需独立短生命周期 AudioSource）
- 9 延迟校准界面（没做；原版算法 0.5s/拍、5 拍一循环、8 次平均，写 judge_offset / visual_offset）
- 3 的两个尾巴：DF COUNTDOWN（AppController.cs:97 只有注释）、stopmotion 按循环数的连击显示

## 参考资料
- 旧版 GML 转储：本地参考笔记（可能比当前 6.2.2.2 旧，关键结论要用
- 现导命令：
    'D:\Steam\steamapps\common\vividstasis\原版游戏数据' -c gml_GlobalScript_LoadSongData -o "$env:TEMP\vivid_code"
- 原版缓存：%LOCALAPPDATA%\VIVIDSTASIS\Custom Songs\<曲目>\<难度>.stats_custom / .vmv
  .stats_custom 的 checksum = sha1(.vsc) [+ sha1(.vsm)]；六维面板优先用它，保证与原版逐字一致。

## 工作方式
先用 `[Y] —` 一行复述任务，再给目标和步骤，然后直接开始改代码/跑验证；一次做完一个完整结果，
中途不要问范围、不要贴免责声明。缺参数就填占位符继续。做完给：改了什么、怎么验证的、
还剩什么。不要提交 git，除非我明确要求。

这次要做的是：<在这里写你的条目，例如「继续第 5 条，先给选曲界面做一次耗时采样，再决定改哪里」>
```

---

## 用法说明

- 直接复制上面代码块整段，把最后一行 `<在这里写…>` 换成具体任务即可。
- 若只想让新会话「接着上次继续」，把最后一行写成：`先跑一遍基线与 64 套回归，然后从第 5 条开始，先量再改。`
- 不要依赖旧会话的记忆：`000ui-better.txt` + 本 prompt + 交接文档三者已经覆盖上下文。
