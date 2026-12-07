# 交接：Custom MPF (cmpf) 落地

日期：2026-11-27
范围：`ModValueStore` 存储层 → cmpf 语言核心 → 宿主 → 运行器 → 回调消费端 → 输入/判定

---

## 一句话状态

cmpf 从零做到可用：脚本能解析执行、能读写 gimmick、能驱动全部回调型特效、能读输入和判定。
两张第三方谱面（`satrun`、`blastprocessing_davidjiang`）的 cmpf 脚本已经能跑通。
**本轮所有改动都还没提交**：39 个文件被修改，另外新增 11 个源文件与 2 个诊断脚本，见文末提交建议。

---

## 一、这一轮做了什么

### 1. gimmick 值存储层（R2 基础）

原工程把 gimmick 值当成「时间 → 值」的纯函数（`timeline.ValueAt`），而 cmpf 需要「每帧可写的变量」。
新增 `Assets/Scripts/Play/ModValueStore.cs`，按 `(name, proxy)` 建键，代理 -1 是全局命名空间。

**迁移结果：118 处原始 `ValueAt/ProxyValueAt` 调用降到 1 处**（`GimmickChecker.ShouldRefresh`，故意保留——它是事件触发语义，不是值）。
存储层为空时行为与迁移前**逐位一致**，所以这次迁移不需要回归每一个画面细节。

### 2. cmpf 语言核心（`Assets/Scripts/Play/Cmpf/`）

| 文件 | 行数 | 职责 |
| --- | --- | --- |
| `CmpfValue.cs` | 288 | 值类型（number/string/array/struct/undefined）、运算符语义、`CmpfException` |
| `CmpfLexer.cs` | 190 | 词法，对齐 `mpfTokenize` |
| `CmpfParser.cs` | 1061 | 递归下降解析 + 字节码生成，31 个 opcode 与 `MPF_OP_*` 编号一致 |
| `CmpfVm.cs` | 338 | 栈式虚拟机 + 函数表 + 运行态 |
| `CmpfBuiltins.cs` | 228 | 24 个无副作用白名单函数（数学/字符串/数组/结构/随机/缓动） |
| `CmpfGameAccess.cs` | 67 | `ICmpfInput` / `ICmpfGameVars` / `ICmpfJudge` 三个宿主接口 |
| `CmpfMessages.cs` | 51 | `short_msg` 的屏幕消息队列（最多 4 条、3 秒） |
| `CmpfScriptHost.cs` | 545 | 全部游戏侧函数注册 + 调度 + 属性 |
| `CmpfScriptLibrary.cs` | 144 | `cmpf/` 目录扫描、`[难度].[名字].vsmpf` 解析、GLOBAL 兜底 |
| `CmpfScheduler.cs` | 171 | 计划写入、脚本补间、回调触发队列 |
| `CmpfRunner.cs` | 218 | 区间调度（`::Init::`/`::Main::`/`::Finish::`） |
| `Assets/Scripts/Play/ModDefaults.cs` | — | 129 个标准 gimmick 的出厂默认值 + 车道族模式 |

### 3. 回调消费端（23 个名字全部接通）

斩击 3、烟花 2、闭幕 2、侧影 9、`df_sideline2`、`plaudite_pburst`、`angelstar_checker_set`、
`jumpto_beat`、`jumpto_s`、`playspeed`、`recolor`、`changeskin`。

统一由 `Game.RouteCmpfTrigger(trigger)` 按 **(名字, 阶段)** 分派；只有开始行为的 gimmick 把 End 阶段当空操作消费掉，
不会误报「没有处理器」。

### 4. 两张真实谱面的排障（本轮最后一段，最容易再犯）

| 现象 | 根因 | 修复 |
| --- | --- | --- |
| satrun 完全没效果 | 脚本首帧 `get_mod_val("imgidx_sat")`，该键只在 vsp 声明、store/时间轴都没有 → `FuncExecError` → 脚本停用 | `ModDefault` 提供者：VSP 图像轨道、文本轨道、`ModDefaults` 表 |
| blastprocessing 除鼠标外没效果 | `get_game_var_global` / `get_game_var_instance` 未实现，首次调用就 NameError | 新增 `ICmpfGameVars`，`AppController` 实现 |
| satrun 死亡时脚本被打死 | `jumpto_s` 未实现也未登记为回调名 | 补实现 + 加入回调名单 + 路由 |

---

## 二、必须知道的语义（改之前先读这一节）

### 覆盖层三条规则

- **R2 读取**：store 命中就用 store，否则回落时间轴。**store 为空时行为与没有 store 完全相同**。
- **R3 刷新**：脚本执行前，对 store 里每个键判断「时间轴这一帧是否在写它」，是则用时间轴值覆盖。
  判定条件是 **`active(now) || active(prev) || startedBetween(prev, now)`**——第二条是最容易漏的：
  补间收尾那一帧已经不 active，只有靠「上一帧还 active」才能把终点值带进 store。
- **R5 持久**：写过一次没人再写就一直是那个值。`::Init::` 里的一次性 `set_mod_val` 靠这条生效。

### 每帧顺序（`AppController.Update`）

```
clock.Advance
Mods.Refresh(Vsm, previousVisualMs, currentVisualMs)   // 时间轴夺回
CmpfHost.Update(currentVisualMs)                       // 脚本补间 + 计划写入 + 触发队列
CmpfScripts.Update(Vsm, currentVisualMs)               // ::Init:: / ::Main:: / ::Finish::
```

顺序不能改：脚本必须是当帧最后写入者。

### 时间基准

**全部用视觉时间 `VisualTimeMs`**（扣掉判定偏移和视觉偏移），因为所有采样器按这个时间读时间轴。
刷新如果改用歌曲时间，会和时间轴判断错位几十毫秒。

### 有意偏离原版的地方

跳转（`jumpto_beat` / `jumpto_s`）和换谱都会 `Mods.Clear()`。原版 `cc.mod_*` 是普通变量、跳转后保留旧值；
我们清掉，避免一次写入污染跳转后的整首谱。这是**唯一**一处主动偏离，写代码时别再「修回去」。

### 细节约定

- proxy 参数：`set_mod_val` / `set_mod_val_at` 可省略（默认 -1），`tween_mod_val` **不可省略**（原版没给默认值）。
- 判定窗口槽位 0..4 = acrit / crit / great / good / miss，**会话级可变**（`PlaySession.judgeWindows`），
  `set_judge_timing` 就改这个；默认 35/70/110/150/200。
- `get_mod_val` 的存在性判定顺序：store → 时间轴轨道 → proxy 工厂默认 → `ModDefault`（图像/文本/标准表）→ 报错。
- 回调名合法性：`register_mod` 过的 / 文档标注回调型的 23 个名字 / 谱面自己写过的轨道；其余报 NameError。

---

## 三、验证方法

### Unity 编译与执行

```
D:\unities\editors\63LTS\Editor\Unity.exe     # 6000.3.28f1，与工程版本一致
```

- 纯编译：`-batchmode -quit -projectPath E:\infinity-creating -logFile <log>`
- 跑诊断：`-executeMethod InfinityCreating.EditorTools.<Diagnostics>.Run`

**`-executeMethod` 有时会跑在上一版程序集上**（同一进程里既编译又执行）。所以：
先跑一次纯编译，再跑 executeMethod；或者同一条命令连跑两次比对结果。这个坑我踩过两次，浪费了不少时间。

### 两套诊断

```
-executeMethod InfinityCreating.EditorTools.ModStoreDiagnostics.Run
-executeMethod InfinityCreating.EditorTools.CmpfDiagnostics.Run
```

`CmpfDiagnostics` 现在覆盖 19 组、约 180 条断言（`ModStoreDiagnostics` 另有 65 条）：
词法 / 运算 / 字符串 / 控制流 / 数组 / 结构体 / 短路 / 元属性 / 分段 / 内置变量 / 错误类型 /
宿主读写 / 调度 / 调试函数 / 回调几何 / 输入判定 / 颜色 / 皮肤 / 运行器调度。
最后一次运行（连跑两次一致）：

```
CMPF PASS lexer/arith/strings/flow/arrays/structs/shortcircuit/meta/sections/builtins/errors/host/scheduler/debug/callbacks/input/recolor/skin/runner=PASS
```

### 实机截图

```
InfinityCreating.exe -autostart -song <FolderRel> -difficulty <难度> -captureAt <ms> -capturePath <png> -logFile <log>
```

**注意截图对比的噪声**：这套指标在 `fx_TWIRL` 这类整屏旋转的谱面上，同一二进制连跑两次差异可达
`meanAbsDiff≈1.3 / 变化像素 2.2%`（捕获落点差几帧 → 漩涡相位不同）。之前 8 批迁移都在 0.02~0.23
只是恰好卡在同一相位。**不要把 1.3 当成回归**；要么多跑取中位数，要么用静态画面（`-no-proxy-postprocess`）。

### 测试谱现状（`D:\Steam\...\Custom Songs\Self`）

- `cmpf/ENCORE.pulse.vsmpf`：264 字节的测试脚本（当前是斩击 + 消息 + 写日志那一版）
- `ENCORE.vsm` 末尾有 `mpf / 0,1000,pulse`
- `cgmk_config.json` 已改为 `{"ENABLE_STARPARTICLE": true, "ENABLE_SKIN_CHANGE": true}`
- 备份：`ENCORE.before-cmpf.vsm.bak`、`ENCORE.before-fx-demo.D9004EF20368.vsm.bak`

---

## 四、已知缺口

1. **`set_resolution` 仍未实现**（当初扫出来三个缺失 gimmick 之一，另两个 `jumpto_s`/`playspeed` 已补）。
   `blastprocessing_davidjiang` 画面布局异常（左侧轨道被压窄、右侧一张倾斜白图）**与 cmpf 无关**：
   修复前后截图逐像素基本一致，而它 vsm 里有大量 `!set_resolution` 事件 —— 优先怀疑这里。

2. **`sc_firework` 消费端**：用户已在真机确认烟花正常。我本地截图没抓到（探针显示爆开瞬间确实有约 300 个
   不透明像素，但捕获时机/位置没对准）。**不要再当 bug 排查。**

3. **运行器收尾**三件小事：
   - 脚本出错时原版会弹屏幕提示（`o_small_gmk_msg_dialog`），我们只写日志 + `short_msg`
   - `RISK_LEVEL` 权限门控没做，现在所有函数都能调
   - `write_log` 文件名固定 `log_mpf.log`，原版按 `log_mpf.[谱面id].[难度].log`

4. **`get_game_var_global` 的部分全局**（`rscore`/`money`/`battery`/`highest_class`）返回固定值——
   这个移植没有档案系统，只能给中性值。

5. **`Content/` 新素材永远不进仓库**：33 项贴图在 `.gitignore` 里逐个锁死。用户明确要求（版权），
   别再提议提交。

---

## 五、提交建议

改动全部在工作区，`git log` 还停在 `8a431e9`。建议按层次拆 4 个提交：

1. `feat(play): add the mod value store and route every gimmick read through it`
   —— `ModValueStore.cs` + 全部采样器文件的 `ModRead` 迁移
2. `feat(cmpf): add the custom mpf language, host and runner`
   —— `Cmpf/` 全部 11 个文件 + `ModDefaults.cs`
3. `feat(game): run cmpf scripts and route their callbacks`
   —— `Game.cs`、`AppController.cs`、`PlaySession.cs`、各 `*Layer` 的触发入口
4. `test(editor): cover the store, the language and the runner`
   —— `ModStoreDiagnostics.cs`、`CmpfDiagnostics.cs`

`WorkSpaceBackup/`、`examples/` 保持未跟踪。

---

## 六、下一步优先级

1. `set_resolution` 实现 —— 直接影响 blastprocessing 这类依赖高分辨率渲染的谱面。
2. 运行器收尾三件（错误弹窗 / 权限 / 日志文件名），体量都不大。
3. 拿更多真实谱面回归，按下一节的诊断动作定位问题。

---

## 七、两个容易踩的坑（本轮实测）

**脚本「没效果」的第一诊断动作**：看日志里有没有
`[Infinity/Creating] cmpf script <名字>:[类型] at line N.`。
本轮两张谱面的问题都是这个形态——脚本在某一行的函数或 gimmick 我们没接，抛错后整个脚本被停用，
表现就是「完全没效果」。先定位到行，再判断是函数缺失还是 gimmick 没有默认值。

**`changeskin` 的门控**目前只认 `ENABLE_SKIN_CHANGE`。如果之后补上 `ENABLE_*` 五个开关，
记得把它一起接进统一的配置读取，不要留两套门控。
