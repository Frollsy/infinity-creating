# .vsc 时间组（timinggroup）

给谱面加 aff 式语句块，用来做**局部滚动速度**和**局部长条密度**。判定时间、歌曲 BPM、
gmk 的拍位全部不受影响——组只改变"看起来"和长条 tick 的数量。

## 语法

```
// 主时间轴：正常判定，速度 1，密度跟随全局 BPM
0,3,0,b:120
1000,0,0

timinggroup(id=1, speed=1.4, density=240){
  3000,0,1
  density(2500,480)
  2800,2,0,3400
};

timinggroup(id=2, noinoput, speed=-0.75){
  5000,0,2
};
```

规则：

- 头行必须独占一行：`timinggroup(<属性>){`，括号和属性都可以省略（`timinggroup{`）。
- 尾行是 `}` 或 `};`。块**不能嵌套**。
- 块内只放 note 行和 `density(...)`；组内写 `type 3`（BPM）会被忽略并警告——改 BPM 请写在组外。
- `//` 注释可以写在任意行的行首或行尾。
- 属性用逗号分隔：
  - `id=<整数>`：组号，1..99、全谱唯一；供 `.vsm` 的 `...groupN` 引用。不写会自动分配。
  - `speed=<数>`：滚动倍率，非 0、绝对值不超过 8；负数是反向滚动。
  - `density=<BPM>`：本组长条密度的默认 BPM，必须大于 1。
  - `noinput`（别名 `noinoput`、`fake`）：假 note 组，只画不判定（见下）。
- 组内 `density(ms,bpm)`：从该毫秒起改变本组的长条密度，必须写在块内。

## 语义

**speed** 乘在滚动项上：

```
scroll = scrollspeed × scrollind × velocity × group.speed
        × group_scrollfactor × group_velocityfactor
Y = 144 - ((distance - yOffset) * 0.1 + driven * bps * 22) * scroll - wave...
```

只影响 note / hold 的画面位置；判定时间、判定窗口、X 位置、`beat` 横向运动、BPM 与拍位都不变。
和 `scrollspeed`、`scrollind`、`velocity` 是相乘关系。

**density** 只参与长条 tick 的计算（`PlaySession.Build`）：

```
msPerBeat = 60000 / densityBpm
parts = floor((end - start - 150) / msPerBeat)
```

取值顺序是「组内最近的 density 点 → 组属性 `density` → 全局 BPM」。没有 density 的组和原来完全一致。
长条只在**开始时刻**取一次密度，中途改密度不影响已经在场上的长条（和全局 BPM 的行为相同）。
tick 数会进入 `NoteCount`，所以密度会连带影响分数权重，这是预期行为。

**假 note（noinput）**：组内 note 只画不判定——不进入判定游标、不计 combo/准确率/分数、不计物量。
芯片/ bumper / 地雷照常按组速度下落，越过判定线后继续下移并在 200ms 内淡出；hold 整条一起继续下落，
尾过线后再淡出（淡出以尾为准）。同轨同时间的真 note 不受影响，假 note 也不会占判定游标。
`NoteCount`、`NoteValue`、结算与存档都不包含假 note。

## 组级 gmk（v2）

组可以在 `.vsm` 里单独动，轨道名是在 mod 后加 `group<id>`：

```
0,0,linear,0,40,xoffsetgroup1,-1       // 组 1 右移 40
0,4,linear,0,0.5,notealpgroup2,-1     // 组 2 淡到 0.5
2,0,linear,1,2,scrollspeedgroup2,-1   // 组 2 滚动再乘 2
```

- 不带后缀的名字仍是全局值，作用于所有组；`groupN` 是叠加在全局上的**增量/倍率**，不是覆盖。
- 支持的 mod：`xoffset`、`yoffset`、`xoffsetb`、`yoffsetb`、`noterot`（增量）；
  `notealp`、`scrollspeed`、`velocity`（倍率）。
- 车道×组也支持：`xoffsetind0..6`、`yoffsetind0..6`、`xoffsetindb0..6`、`yoffsetindb0..6`、
  `notealpind0..6`、`scrollind0..6` + `group<id>`，例如 `xoffsetind0group3`。
- 引用了不存在的组会加载警告。

## 常见组合（手写参考）

鬼影层：不判定、半速、偏冷色（颜色需要后续组属性，当前用速度/透明度区分）：

```
timinggroup(id=1, noinput, speed=0.6){
  1000,0,0
  1200,0,1
};
```

加速高亮层：整组 2 倍速，可用 `scrollspeedgroup` 再叠加时间变化：

```
timinggroup(id=2, speed=2){
  3000,0,2
  3200,0,3
};
```

组内单独的长条密度（前疏后密）：

```
timinggroup(id=3, density=240){
  density(4000,480)
  3500,2,0,5500
};
```

配合组级 gmk 移动整个层：

```
0,0,linear,0,40,xoffsetgroup1,-1
0,4,linear,0,0.5,notealpgroup1,-1
```

手写时重点检查：每个块 `id` 唯一且闭合、块内没有 type 3、`density` 的 bpm 大于 1、
`...groupN` 的 N 与块 `id` 对得上。

## 兼容

没有 `timinggroup` 语句块的 `.vsc` 解析结果、warning 数与行为都不变。
`timinggroup` 头、`density(...)` 行不会被当成 note 解析，也不会写进 `VscChart.Events`，
所以不会影响 `.vsm` 的 BPM 表和 `Oracle` 对拍。
