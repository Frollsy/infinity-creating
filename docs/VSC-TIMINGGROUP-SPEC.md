# `.vsc` 时间组（timinggroup）格式说明 v2

适用实现：Infinity/Creating（2026-11-29，S1+S2 完成版）
用途：让制谱器生成带**局部滚动速度**、**局部长条密度**、**假 note** 的 `.vsc`。

本文以实现源码为准（`Assets/Scripts/Chart/VscChart.cs`、`Play/PlaySession.cs`、
`Play/NoteMotion.cs`、`View/PlayfieldView.cs`）。文中「实现」均指这套代码当前行为，
制谱器按此输出即可保证导入后行为一致。

---

## 1. 文件与行处理

- 编码 UTF-8；允许开头有 BOM；换行 LF 或 CRLF 均可。
- 按 `\n` 切行，每行先去掉行尾 `\r`。
- **注释**：行内任意位置出现 `//`，从它开始到行尾全部丢弃（含行首注释）。
  因此数据字段里不能出现 `//`。
- 去掉注释后 `Trim()`；空行跳过。
- 其余行按下面顺序判定，命中一条就进入下一行：
  1. `timinggroup` 头行
  2. 块结束行 `}` 或 `};`
  3. `density(...)` 行
  4. 普通 note 行（CSV）
- 行号从 1 开始，警告文本里的 `line N` 用原始文件行号。

---

## 2. 语法

```
file      := ( blank | comment | block | density | note )*

block     := header note* close
header    := "timinggroup" ws? "(" attrlist? ")" ws? "{"     // 括号整段可省略
           | "timinggroup" ws? "{"
close     := "}" | "};"        // 分号可选，前后空白忽略
attrlist  := attr ("," attr)*
attr      := "id" "=" integer
           | "speed" "=" number
           | "density" "=" number
           | "noinput" | "noinoput" | "fake"
density   := "density" ws? "(" number "," number ")"
note      := number "," number "," number ( "," raw )?
```

- 关键字 `timinggroup`、属性名、标志都不区分大小写。
- 数字使用 `double` 解析（不区分区域的 `.` 小数点）；制谱器请只输出普通十进制，如 `1.5`、`240`、`-0.75`。
- **块不能嵌套**。
- 块内的 `density` 只影响当前块；块外不允许。
- 这是 `.vsc` 的扩展，不改变原有 note 行的含义。

---

## 3. 头行与属性

头行必须**独占一行**（去掉注释和首尾空白后）：

```
timinggroup(){ ... }
timinggroup(speed=1.4){ ... }
timinggroup(noinoput, speed=-0.75){ ... }
timinggroup ( speed = 1.5 , density = 240 ) { ... }   // 空格随意
timinggroup{ ... }                                     // 无属性
```

判定细节（与实现一致）：

- 行首必须是 `timinggroup`，且紧跟的字符是 `(`、`{` 或空白；`timinggroupx...` 不会被当成头行。
- 行尾必须是 `{`；`timinggroup(){;` 这类写法不会被当作头行。
- 属性取**第一个 `(` 到最后一个 `)`** 之间的内容，再按 `,` 切分。
- 每个属性去首尾空白；空项忽略；`key=value` 时 key/value 各自去空白。
- 同一个头里重复写同名属性：**后写的覆盖先写的**（按出现顺序处理）。

### 3.1 属性表

| 属性 | 形式 | 默认 | 合法范围 | 作用 |
| --- | --- | --- | --- | --- |
| `id` | `id=<整数>` | 自动分配 | 1..99，唯一 | 组号，供 `...groupN` 轨道引用 |
| `speed` | `speed=<数>` | `1.0` | 有限数，`!= 0`，`|speed| <= 8` | 本组滚动倍率；负数反向 |
| `density` | `density=<BPM>` | 继承全局 BPM | `> 1` | 本组长条 tick 的默认密度 |
| `noinput` | 裸标志 | 否 | `noinput` / `noinoput` / `fake` | 假 note 组：只画不判定 |

非法值的处理（不会让整行/整块失败）：

- `speed` 非法 → 保留该属性此前的值（默认 1.0）+ 警告。
- `density` 非法 → 保留此前的值（默认继承）+ 警告。
- 未知属性 → 警告 + 忽略该属性，块照常打开。

### 3.2 组号

- 主时间轴固定组号 `0`，速度 1、正常判定、密度继承全局。
- 块可以用 `id=<整数>` 显式指定组号，范围 **1..99**，全谱唯一。
- 没写 `id` 的块自动分配**当前最小的空闲号**（从 1 开始）。
- 重复的 `id` 会警告并当作“没写”，自动分配空闲号；不会覆盖已有组。
- `id=0`、非整数、越界都会警告并按“没写”处理。
- 组号只用于 `...groupN` 轨道引用；制谱器应始终写显式 `id`，这样插入/删除块不会让引用错位。
- 块结束后回到组 0；空块也会占一个组号（无副作用）。
- 文件结束时仍未闭合的块：警告 `line N: timinggroup block is not closed`（N 是头行行号），
  已读入的 note 仍归该组。

---

## 4. `density(ms,bpm)` 点

```
density(2500,480)
density ( 0 , 240 )      // 关键字后可有空白
```

- 只在块内合法；块外出现 → 警告并忽略。
- 括号内必须是 2 个字段：`ms`、`bpm`。
  - `ms`：任意有限数（允许负数、允许小数）。
  - `bpm`：必须 `> 1`。
- 语义：从 `ms` 起，本组的长条密度按 `bpm` 算，直到下一个更晚的点。
- 排序：解析结束后按 `ms` **稳定排序**；同一 `ms` 出现多个点时，**后声明的那个生效**
  （制谱器仍建议不要生成重复 `ms`）。
- 点可以乱序书写，解析会排序；但建议按 `ms` 升序输出，便于人读。
- 不存在的时刻取值顺序：组内最近一个 `ms <= 目标时间` 的点 → 头行 `density` → 全局 BPM。

---

## 5. 组级与车道×组 gmk 轨道（vsm，v2 新增）

组可以像普通 gmk 一样在 `.vsm` 里被动画驱动，轨道名是在现有 mod 名后加 `group<id>`：

```
0,0,linear,0,40,xoffsetgroup3,-1
0,4,linear,0,0.5,notealpgroup3,-1
2,0,linear,1,2,scrollspeedgroup3,-1
```

- `<id>` 必须是当前谱面里某个 `timinggroup(id=<id>)` 的组号（1..99）。
- 不带后缀的名字仍是**全局**值，作用于所有组（包括主组）；带后缀的值是**叠加**在全局上的增量/倍率，不是覆盖。
- 组没写某个轨道时：增量取 0，倍率取 1，行为与没有该功能完全一致。
- 组 id 不存在的轨道 → 加载警告 `mod '...' references missing timinggroup N`，不生效。
- 组级（整组所有轨道）和“车道 × 组”（`xoffsetind0group3` 等）都支持；车道号 0..6，
  后缀顺序固定为 `base + group<id>`，例如 `xoffsetind0group3`、`notealpind2group3`。
- 其他组合（如 `boost_timeind0group3`）会警告 `'...' is not a group-scoped mod`，暂不生效。

| mod | 无后缀（全局） | `groupN` | 合成 |
| --- | --- | --- | --- |
| `xoffset` / `yoffset` / `xoffsetb` / `yoffsetb` | 基准 | 增量 | 全局 + 组增量 |
| `noterot` | 基准 | 增量（度） | 全局 + 组增量 |
| `notealp` | 基准 | 倍率 | 全局 × 组倍率 |
| `scrollspeed` | 基准 | 倍率 | 全局 × 组倍率 |
| `velocity` | 基准 | 倍率 | 全局 × 组倍率 |
| `xoffsetind0..6` / `yoffsetind0..6` / `...indb...` | 基准 | 增量 | 全局 + 组增量 |
| `notealpind0..6` / `scrollind0..6` | 基准 | 倍率 | 全局 × 组倍率 |

合成后的值再与 `.vsc` 的 `speed` 属性相乘（speed 是静态倍率，gmk 是它的时间轴版本）。
`notealp` 最终还会乘以 hold 未按住的 0.5 衰减和假 note 的淡出；`xoffset`/`yoffset` 只改画面位置，
不改判定。组级 gmk 对真 note 和 `noinput` 假 note 一视同仁。

示例（`.vsc`）：

```
timinggroup(id=3, speed=1.5){
  1000,0,0
  2000,2,0,3000
};
```

`.vsm`：

```
0,0,linear,0,40,xoffsetgroup3,-1       // 整组右移 40px
0,4,linear,0,0.5,notealpgroup3,-1     // 4 拍内淡到 0.5
2,0,linear,1,2,scrollspeedgroup3,-1   // 2 拍起滚动再乘 2
```

---

## 6. note 行

格式与原来完全一样：`time,type,lane,extra`。

| type | 含义 | extra |
| --- | --- | --- |
| 0 | 普通 note | 无/忽略 |
| 1 | bumper wide | 无/忽略 |
| 2 | hold | 结束时间（ms，数字） |
| 3 | BPM 变化 | `b:<bpm>\|t:..\|v:..\|s:..`，只读取 `b:` |
| 6 | 键位 mine | 无/忽略 |
| 7 | bumper mine | 无/忽略 |
| 8 | bumper timing | 无/忽略 |

- 至少 3 个字段；数字按 `double` 解析，`type`/`lane` 取整（截断）。
- 块内的 note 自动归当前组；`extra` 语义不变。
- hold（type 2）必须写结束时间；第 4 字段为空时按 `End = 0` 处理（不会警告）。
- **块内禁止 type 3**：会被丢弃并警告
  `line N: BPM changes must stay outside a timinggroup; use density(ms,bpm)`。
  歌曲 BPM 表不会因此改变。
- BPM 行写在块外时，仍然和以前一样同时驱动歌曲 BPM 与长条密度（全局）。

---

## 7. 运行时语义

### 6.1 speed

滚动项：

```
scroll = scrollspeed × scrollind × velocity × group.speed
        × group_scrollfactor × group_velocityfactor
Y = 144 − ((distance − yOffset) × 0.1 + driven × bps × 22) × scroll
      − wave × 0.2 × sin(distance × 0.006578947368421052)
      − boost 项
```

- 只影响 note / hold 的画面位置；**不影响**判定时间、判定窗口、X 位置、`beat` 横向运动、BPM、拍位。
- 与全局 `scrollspeed`、`scrollind`、`velocity` 相乘；全局 `scrollspeed=0` 仍会冻住所有组。
- 负 speed 反向滚动；同一组的 hold 头/身/尾一起缩放。
- `wave` 与 `boost` 不乘组速度（它们在公式里是独立加项）。

### 6.2 density

只参与 hold 的 tick 划分（`PlaySession.Build`）：

```
msPerBeat = 60000 / densityBpm
parts = floor(max(0, end − start − 150) / msPerBeat)
NoteCount += 2 + parts
```

- 只在 hold **开始时刻**取一次密度；中途改动不影响已经在场上的 hold（和全局 BPM 一样）。
- tick 数进入 `NoteCount`，因此会改变每 note 分值权重——这是密度应有的效果。
- 对 `noinput` 组无意义（假 hold 不产生 tick，也不计物量）。

### 6.3 noinput（假 note）

- 只画，不判定：
  - 不进判定游标、不会 miss、不计 combo / 准确率 / 分数、不计 `NoteCount`；
  - 同轨同时间的真 note 不受影响，照常可以打；
  - hold 不产生 tick、不进入按住状态；mine 不做 dodge 判定。
- 画面表现：芯片/bumper/mine 越过判定线后继续下移，并在 200ms 内淡出；
  hold 整条继续下落，以**尾**越过判定线的时间开始淡出。
- 假 note 使用所属组的 `speed`，其余表现（皮肤、alpha、旋转、xoffset 等）与普通 note 相同。

---

## 8. 警告一览（制谱器自检用）

| 触发 | 警告文本（`N` 为行号） | 结果 |
| --- | --- | --- |
| 块外 `}` / `};` | `line N: '}' without a timinggroup` | 忽略该行 |
| 头行不以 `{` 结尾 | `line N: timinggroup header must end with '{'` | 不打开块，行忽略 |
| 块内再写头行 | `line N: nested timinggroup is not supported` | 忽略内层头，仍在原块 |
| 未知属性 | `line N: unknown timinggroup attribute 'x'` | 忽略该属性 |
| 非法 speed | `line N: timinggroup speed must be nonzero and within +/-8` | 保留旧值 |
| 非法 density | `line N: timinggroup density must be a BPM greater than 1` | 保留旧值 |
| `id` 非法 | `line N: timinggroup id must be an integer 1..99` | 当作未写，自动分配 |
| `id` 重复 | `line N: timinggroup id N is already used` | 当作未写，自动分配 |
| vsm 引用不存在的组 | `VSM line N: mod 'x' references missing timinggroup K` | 该轨道不生效 |
| vsm 组后缀但 base 不支持 | `VSM line N: 'x' is not a group-scoped mod` | 该轨道不生效 |
| `density` 缺括号/字段 | `line N: density expects (ms,bpm)` | 忽略该行 |
| 块外 `density` | `line N: density points are only allowed inside a timinggroup` | 忽略该行 |
| `density` 数值非法 | `line N: density expects (ms,bpm) with bpm > 1` | 忽略该行 |
| 块内 type 3 | `line N: BPM changes must stay outside a timinggroup; use density(ms,bpm)` | 丢弃该事件 |
| note 字段 < 3 | `line N: fewer than 3 fields` | 忽略该行 |
| note 前三字段非数字 | `line N: non-numeric` | 忽略该行 |
| hold 结束时间非数字 | `line N: hold end not numeric` | 事件保留，`End=0` |
| 文件结束时块未闭合 | `line N: timinggroup block is not closed`（N=头行） | 已读 note 仍属该组 |

解析器不会因为以上警告中断；一个谱面可以同时有多条警告。

---

## 9. 边界示例

### 9.1 最小合法块

```
0,3,0,b:120
timinggroup(speed=2){
  1000,0,0
};
```

组 1：speed 2，两个 note 正常判定。

### 9.2 速度 + 密度 + 假 note

```
0,3,0,b:150
timinggroup(speed=1.4, density=240){
  1000,0,0
  density(2500,480)
  3000,2,1,4200
};
timinggroup(noinoput, speed=-0.75){
  5000,0,2
  5200,7,1
};
6000,0,3
```

- 组 1：1000 的 note 与 3000–4200 的 hold 用速度 1.4；hold 在 3000 开始时取 480
  （2500 的密度点已生效；`density=240` 只是 2500 之前的长条会用的默认值）。
- 组 2：反向 0.75 的假 note，只画不判定。
- 6000 的 note 回到主组（速度 1、正常判定）。

### 9.3 同 ms 的 density 点（后声明生效）

```
timinggroup(){
  density(1000,240)
  density(1000,480)
  1500,2,0,2500
}
```

效果等同 `density(1000,480)`：1500 开始的 hold 使用 480 BPM 的密度。

### 9.4 组内 BPM（非法）

```
timinggroup(){
  0,3,0,b:300      // 被丢弃 + 警告
  1000,0,0
}
```

歌曲 BPM 保持组外的值；这条 note 仍属于该组。

### 9.5 嵌套（非法，不要生成）

```
timinggroup(speed=1.5){
  1000,0,0
  timinggroup(speed=2){     // 警告，忽略内层头
    2000,0,1
  }                          // 这个 } 会关闭外层块
  3000,0,2                   // 已经回到主组
}                            // 落单的 }，产生 "without a timinggroup" 警告
```

实现不做嵌套；内层的 `}` 会按"关闭当前块"处理，导致后面的行提前回到主组。
制谱器必须保证块不嵌套。

### 9.6 未闭合

```
timinggroup(speed=2){
  1000,0,0
```

EOF 时警告 `timinggroup block is not closed`，1000 这条 note 仍属组 1，之后（没有之后）不会回到主组。
制谱器必须闭合每一块。

### 9.7 非法 speed / density

```
timinggroup(speed=0){}        // speed 保留 1.0 + 警告
timinggroup(speed=9){}        // 同上
timinggroup(density=1){}      // density 保留"继承" + 警告
timinggroup(density=0){}      // 同上
timinggroup(speed=-2){}       // 合法：反向 2 倍
```

### 9.8 注释

```
// 整行注释
timinggroup(speed=1.5){   // 头行尾注释
  1000,0,0                // note 尾注释
}
```

注意：数据字段里不能出现 `//`。

### 9.9 空块与无属性

```
timinggroup(){}
timinggroup{}
```

两者都合法，各占一个组号，speed=1、正常判定、密度继承。

### 9.10 假 note 与真 note 同轨同时间

```
timinggroup(noinput){
  2000,0,0
}
2000,0,0
```

两条都画；只有块外那条参与判定、combo、分数与物量。

---

### 9.11 显式 id 与组级 gmk

```
timinggroup(id=3, speed=1.5){
  1000,0,0
};
timinggroup(id=7){
  2000,0,1
};
```

```
0,0,linear,0,40,xoffsetgroup3,-1
0,0,linear,0,0,xoffsetgroup9,-1     // 警告：谱面里没有组 9，不生效
```

- `xoffsetgroup3` 只作用于组 3；全局 `xoffset` 仍然作用于所有组。
- 组 7 不受组 3 的轨道影响。
- 组 id 不存在 → `references missing timinggroup 9` 警告，轨道被忽略。

---

## 10. 参考实现（C# 关键片段）

### 9.1 行处理顺序

```csharp
string line = lines[ln].TrimEnd('\r');
int comment = line.IndexOf("//", StringComparison.Ordinal);
if (comment >= 0) line = line.Substring(0, comment);
string trimmed = line.Trim();
if (trimmed.Length == 0) continue;

if (TryTimingGroupHeader(...)) continue;

if (trimmed == "}" || trimmed == "};") {
    if (!inGroup) chart.Warnings.Add("line " + (ln + 1) + ": '}' without a timinggroup");
    else { inGroup = false; current = chart.Groups[0]; }
    continue;
}

if (TryDensityPoint(...)) continue;

string[] parts = line.Split(',');
// <3 字段 / 非数字 → 警告并跳过
if (type == 3 && inGroup) { /* 警告并丢弃 */ continue; }

var ev = new VscEvent {
    Ms = ms, Type = type, Lane = lane,
    GroupId = inGroup ? current.Id : 0,
};
```

### 9.2 头行与属性

```csharp
if (!trimmed.StartsWith("timinggroup", StringComparison.OrdinalIgnoreCase))
    return false;
int after = "timinggroup".Length;
if (trimmed.Length > after) {
    char next = trimmed[after];
    if (next != '(' && next != '{' && !char.IsWhiteSpace(next)) return false;
}
if (inGroup) { warn("nested timinggroup is not supported"); return true; }
if (!trimmed.EndsWith("{")) { warn("timinggroup header must end with '{'"); return true; }

var group = new VscGroup { Id = chart.Groups.Count, Line = line };
int open = trimmed.IndexOf('(');
int close = trimmed.LastIndexOf(')');
string attributes = open >= 0 && close > open
    ? trimmed.Substring(open + 1, close - open - 1) : "";
ParseGroupAttributes(attributes, group, chart, line);
chart.Groups.Add(group);
current = group;
inGroup = true;
```

```csharp
foreach (string raw in attributes.Split(',')) {
    string item = raw.Trim();
    if (item.Length == 0) continue;
    int equals = item.IndexOf('=');
    if (equals < 0) {
        if (item.Equals("noinput", StringComparison.OrdinalIgnoreCase)
            || item.Equals("noinoput", StringComparison.OrdinalIgnoreCase)
            || item.Equals("fake", StringComparison.OrdinalIgnoreCase))
            group.NoInput = true;
        else
            warn("unknown timinggroup attribute '" + item + "'");
        continue;
    }
    string key = item.Substring(0, equals).Trim();
    string value = item.Substring(equals + 1).Trim();
    if (key.Equals("speed", StringComparison.OrdinalIgnoreCase)) {
        if (!TryParseDouble(value, out double speed) || !double.IsFinite(speed)
            || speed == 0.0 || Math.Abs(speed) > 8.0)
            warn("timinggroup speed must be nonzero and within +/-8");
        else
            group.Speed = speed;
    } else if (key.Equals("density", StringComparison.OrdinalIgnoreCase)) {
        if (!TryParseDouble(value, out double bpm) || !(bpm > 1.0))
            warn("timinggroup density must be a BPM greater than 1");
        else
            group.DensityBpm = bpm;
    } else {
        warn("unknown timinggroup attribute '" + key + "'");
    }
}
```

### 9.3 密度点与取值

```csharp
if (!trimmed.StartsWith("density", StringComparison.OrdinalIgnoreCase)) return false;
int open = trimmed.IndexOf('(');
int close = trimmed.LastIndexOf(')');
if (open < 0 || close <= open) { warn("density expects (ms,bpm)"); return true; }
if (!inGroup) { warn("density points are only allowed inside a timinggroup"); return true; }

string[] parts = trimmed.Substring(open + 1, close - open - 1).Split(',');
if (parts.Length < 2
    || !TryParseDouble(parts[0], out double ms)
    || !TryParseDouble(parts[1], out double bpm)
    || !double.IsFinite(ms) || !(bpm > 1.0)) {
    warn("density expects (ms,bpm) with bpm > 1");
    return true;
}
group.Density.Add(new VscDensityPoint { Ms = ms, Bpm = bpm });
```

```csharp
// 稳定排序，同 ms 保留声明顺序
var sorted = group.Density.OrderBy(p => p.Ms).ToList();

public double DensityAt(double ms, double globalBpm)
{
    for (int i = Density.Count - 1; i >= 0; i--)
        if (Density[i].Ms <= ms) return Density[i].Bpm;
    return double.IsNaN(DensityBpm) ? globalBpm : DensityBpm;
}
```

### 9.4 hold tick 与滚动

```csharp
double densityBpm = group != null && group.HasDensity
    ? group.DensityAt(e.Ms, bpm)
    : bpm;
if (!(densityBpm > 1.0)) densityBpm = bpm;
double msPerBeat = 60000.0 / densityBpm;
int parts = (int)Math.Floor(Math.Max(0, e.End - e.Ms - 150.0) / msPerBeat);
NoteCount += 2 + parts;
```

```csharp
double ScrollForLane(int lane, int group)
    => ScrollSpeed * LaneScroll(lane) * Velocity * GroupSpeed(group);
```

---

## 11. 制谱器输出清单

- [ ] 每个 `timinggroup` 头独占一行，且以 `{` 结尾。
- [ ] 每个块都有配对的 `}` 或 `};`；不写嵌套块。
- [ ] 每个块写显式 `id=`（1..99、全谱唯一），方便 `.vsm` 的 `...groupN` 引用。
- [ ] 属性只用 `id=`、`speed=`、`density=`、`noinput`/`noinoput`/`fake`；`noinput` 不要写成 `noinput=1`。
- [ ] `speed` 非 0、绝对值 ≤ 8；需要反向就写负数。
- [ ] `density` > 1；不确定就省略，继承全局。
- [ ] `density(ms,bpm)` 只写在块内，`bpm > 1`，`ms` 唯一且升序（不建议重复）。
- [ ] 块内不要写 type 3（BPM）行。
- [ ] 组级/车道×组 gmk 只用白名单：`xoffset/yoffset/xoffsetb/yoffsetb/noterot/notealp/scrollspeed/velocity`，
      以及 `xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6`、`notealpind0..6`、`scrollind0..6` + `group<id>`。
- [ ] 写 `...groupN` 前确认谱面里有 `id=N` 的块；组号改动时同步更新 `.vsm`。
- [ ] note 行保持原有 `time,type,lane,extra`；hold 的 `extra` 是数字结束时间。
- [ ] 需要"只画不判定"的物件放进 `noinput` 组，并接受它们不计物量/分数。
- [ ] `.vsc` 以 UTF-8 写出；注释用 `//`，且不要出现在字段值里。
- [ ] 生成后可以用播放器的日志自检：解析警告会带 `line N`。

---

## 12. 明确不支持

- 判定组（每组独立判定窗口/偏移）——本格式不提供。
- 每组独立 BPM/拍相位（影响 gmk 的 beat、`driven`）——不提供；组内 type 3 会被拒绝。
- 块嵌套、按名字复用组、跨文件引用组。
- 未列入白名单的“车道 × 组”组合（例如 `boost_timeind0group3`）——会警告并忽略。
- 组级 tint / order / skin 等静态视觉属性——后续版本；数值型组视觉已由 `...groupN` 提供。
- 假 note 参与判定、连击、分数、物量。

---

## 13. 版本

- v2（2026-11-30）：新增显式 `id`、组级与车道×组 gmk 轨道（`...groupN`）、组 id 校验与缺失引用警告。
- v1（2026-11-29）：speed、density（含 `density(ms,bpm)` 点）、noinput 假 note、`//` 注释、
  稳定 density 排序与全部边界警告。
