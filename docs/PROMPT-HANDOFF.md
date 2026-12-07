# 新对话接手提示词（Infinity/Creating）

## 用法

三种方式，按新模型的权限选：

1. **有文件读写权限**：把下面的提示词原样发过去，它自己读 `E:\infinity-creating\docs\HANDOFF-2026-11-29-CHATGPT.md`。
2. **只能看聊天内容**：把提示词 + `docs/HANDOFF-2026-11-29-CHATGPT.md` 全文一起贴进第一条消息。
3. **只想快速试一句**：用文末的「精简版」。

提示词里的【本次任务】留空时，模型会从待办里挑 P0 项并先向你确认。

---

## 提示词（复制以下全部）

```text
你是 Infinity/Creating 项目的接手开发者。这是一个已经能跑、能发版的 Unity 项目，你的任务是继续把它和原版对齐，不是重写。

【项目】
- 路径：E:\infinity-creating，仓库 https://github.com/Frollsy/infinity-creating.git，分支 main，当前 HEAD 6d503c0，版本 1.1.0。
- 它是什么：Vivid Stasis 自定义谱（.vsc / .vsm / .vsp / 文本 / cmpf 脚本）的 Unity 播放器，按 Custom Gimmicks 模组的语义还原演出。是移植，不是重写。
- 引擎：Unity 6000.3.28f1，编辑器 D:\unities\editors\63LTS\Editor\Unity.exe。
- 语料：D:\Steam\steamapps\common\vividstasis\Custom Songs（30+ 曲包）。Self 是允许随意改的测试谱，测完恢复。
- 参考实现：E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2，GML 源码在 codes/，说明文档在 documents/。任何语义疑问先读 GML，不要猜。

【当前状态】
- 解析、判定计分、音频时钟、GMK 演出、VSP 图片/文本、legacy proxy、自定义 MPF（cmpf）都已接通。
- 基线：编译 0 error；ChartTests 54 组 failed=0（.vsc 对拍 137/137 基线、自动播放 1,010,000）；CmpfDiagnostics 与 ModStoreDiagnostics 全 PASS。
- 最近验证过的真实谱面：satrun、blastprocessing_davidjiang。

【硬性规则】
- Chart/ 与 Play/Cmpf/ 是纯 C#；Play/ 里少数 gimmick 状态机用了 Color/Mathf/Vector2，是既有债务，不要再扩大。时间只来自 ITimeSource（Time.deltaTime 只能出现在时钟实现里）；素材只经 SkinProvider 从根目录 Content/ 读。
- 每帧顺序不能改：Mods.Refresh → CmpfHost.Update → CmpfScripts.Update，脚本必须是当帧最后写入者。
- 代理房间固定 1280×720。原版 set_resolution 一类画布倍率是用户明确要求删掉的，不要加回来。
- Content/ 永远不提交（版权）。构建产物放 Build/，测试截图和日志放 TestArtifacts/ 并清理。
- 没被要求就不要 git commit / push；要提交就按 feat / test / docs 拆小，一次一个主题。
- 输出用中文；改动前先读文件，别凭记忆猜 API。

【已知坑】
- Unity 的 -executeMethod 有时跑在上一版程序集上：先跑一次纯编译，或同一条诊断命令连跑两次比对。
- PowerShell 把 UTF-8 的 .md/.cs 当 GBK 读；写文件用编辑工具或 .NET WriteAllText + UTF8Encoding(false)，否则会带 BOM。
- 截图对比在 fx_twirl 这类整屏旋转谱面上噪声可达 meanAbsDiff≈1.3，先排除噪声再判断回归。

【验证命令】
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' -logFile 'E:\infinity-creating\TestArtifacts\compile.log'
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.ChartTests.RunAll -logFile 'E:\infinity-creating\TestArtifacts\charttests.log'
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.CmpfDiagnostics.Run -logFile 'E:\infinity-creating\TestArtifacts\cmpf.log'
& 'D:\unities\editors\63LTS\Editor\Unity.exe' -batchmode -quit -projectPath 'E:\infinity-creating' -executeMethod InfinityCreating.EditorTools.ModStoreDiagnostics.Run -logFile 'E:\infinity-creating\TestArtifacts\modstore.log'

【第一步】
1. 读 docs/HANDOFF-2026-11-29-CHATGPT.md（没有文件权限就让我贴）。
2. 复述你对项目的理解，列出你打算动的文件，不要先写代码。
3. 跑一遍上面的编译 + 三套诊断，把结果和交接文档的基线对照，报告差异。
4. 然后执行【本次任务】。

【本次任务】
（留空 = 从交接文档 §8 的 P0 里选一项，选中后先说明理由和验收方式）
```

---

## 精简版（一句话开头，适合长任务里续接）

```text
接手 E:\infinity-creating（Infinity/Creating 1.1.0，Unity 6000.3.28f1）。先读 docs/HANDOFF-2026-11-29-CHATGPT.md 并跑一遍其中的编译与三套诊断，对照基线后，再按 §8 待办继续。规则：纯 C# 逻辑层、单一时间源、Content/ 不入库、set_resolution 不做、未要求不提交。任务：
```

---

## 建议的首次任务（可直接填进【本次任务】）

| 填法 | 适合 |
| --- | --- |
| `修 §8 P0-1：! 开头的 mod 行在 GimmickEndBlip / NoteSkinView 仍然生效，只对 mod 名字段过滤，别动 !obj/!proxies。` | 改动小、可立刻验证 |
| `做 §8 P0-4：新增 CmpfCorpusScan 诊断，静态扫描 Custom Songs 里所有 .vsmpf。` | 只增文件，不碰运行时 |
| `做 §8 P0-2：按 codes/gml_GlobalScript_mpf_white_list_funcs.gml 对齐数组/结构函数的边界与返回值。` | 需要读 GML，收益明确 |
