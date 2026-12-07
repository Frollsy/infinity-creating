# BUG：长 hold 按住一会儿就整条消失

**状态：已修复（2026-10-27）。**

修复内容（`Assets/Scripts/View/PlayfieldView.cs`）：
1. 剔除条件改成按「整条的最晚时间」：`visibleUntil = Hold ? max(Ms, End) : Ms`，hold 的尾巴没出窗就不会被剔；
2. 顺带把渲染整体换成原版 320×180 像素网格：判定线 y=36、轨位 126/149/172/195、note 23×7；
3. 一次性 note 过判定线后不再继续画到线下（`y < JudgeY` 跳过）——**这条只对 chip / bumper / mine 生效**。
   第二版曾把它放在 hold 分支之前，导致「hold 头一过线整条消失」，已修：hold 自己按 `[JudgeY, TopY]` 夹取；
4. 修掉一个渲染副作用：hold 主体的下边界原来会探到判定线下方 1 单位，现在夹在 `[JudgeY, TopY]`；
5. bumper 改成**两轨宽的程序化色块**（46×7，居中骑在缝上，正好盖住它对应的两条轨），颜色取自
   `sp_note_bumper_normal_0/1/2`（#041EFF / #D000FF / #F20D27）。

验证：`Build/InfinityCreating.exe` 里 0:03.3 的 `3200→4800` hold，头已过判定线 100ms，整条（含贴住判定线的头帽）仍然可见；
修复前同一时刻整条是空的。

## 症状（修复前记录）

长条 hold（比如 `BLOM/ENCORE` 里 3.2s → 9.6s 那种）按下后大约 **0.4 秒**，整条（包括还在画面里的尾巴）就不见了；
判定本身没坏——分数/combo 还在正常涨，只是**不再绘制**。

## 根因

`Assets/Scripts/View/PlayfieldView.cs` 的渲染剔除只看了 **note 的头时间**：

```csharp
// Render(double nowMs)
for (int i = 0; i < notes.Count; i++)
{
    var n = notes[i];
    if (n.Ms < nowMs - 400) continue;     // ← 就是这里
    if (n.Ms > nowMs + LookaheadMs) break;
```

- 这个 `400ms` 的本意是"刚过判定线的 note 再多画 0.4s 就收掉"。
- 但 hold 的 `Ms` 是**头**的时间，`End` 才是尾巴。头一过 400ms，`continue` 直接把整条裁掉，
  于是尾巴还在很远的未来也照删不误。
- 这也解释了为什么"只有过长的 hold"出问题：短 hold（<400ms）整个生命周期都在这个窗口里，
  压根看不出来；长 hold 只要超过 0.4s 就必然消失。

**影响面**：全 137 张谱 41,051 个 hold 里，**6,030 个（14.7%）时长 > 400ms**，最长 17.5s。
带长 hold 的谱面基本全中（`BLOM/ENCORE`、`APO/ENCORE` 都有 3~10s 的）。

## 为什么判定没受影响

判定在 `PlaySession.UpdateHolds()` 里跑（独立于渲染）：

```csharp
while (h.Piece <= h.Note.Parts && h.Note.Ms + h.Piece * h.Note.MsPerBeat - now <= 0)
{ JudgeNow(Judge.Acrit, true); h.Piece++; }
```

它只依赖 `Note.Ms / MsPerBeat / Parts / End`，不依赖 `PlayfieldView`。所以分数是对的、画面是错的。

## 参考实现（KuroakiGimmick 怎么做的）

仓库：<https://github.com/vivid-stasis-revival/KuroakiGimmick>（C#，无 license 文件 → 只读参考，别拷代码）

它做对了两件事：

1. **按区间而不是起点剔除**。`src/Core/Timing/NoteIndex.cs` 的可见性查询是
   `index.Overlap(earliestEnd, latestStart)`——每个 note 在索引里存 `[Time, End]` 区间，
   只要区间和可见时间窗有交集就还在候选里。hold 的 `End` 没出窗就不会被剔。
2. **画的时候用 `max(y, endY)` 判可见**。`src/Graphics/Scene/SceneRenderer.Playfield.cs`：
   ```csharp
   if (Math.Max(y, endY) < -25 || Math.Min(y, endY) > 205) return;
   ```
   然后 `noteSkin.Hold(lane, x, y, endY, alpha, n.Time <= visualTime, skin)` 同时传头和尾，
   并用 `n.Time <= visualTime`（头是否已经过线）决定"按住中"的皮肤状态。

## 修法（待你确认后再动）

最小改动，只碰渲染：

```csharp
// 剔除改成"取整条的最晚时间"
double visibleUntil = n.Kind == Play.NoteKind.Hold ? Math.Max(n.Ms, n.End) : n.Ms;
if (visibleUntil < nowMs - 400) continue;
if (n.Ms > nowMs + LookaheadMs) break;   // 这条保留：头还没进窗的先不画
```

顺带可改（非必须）：
- 头已经过判定线时不要再画"头端帽"（现在画在屏幕下面，看不见但不干净）。
- 主体裁剪目前是 `[JudgeY-1, TopY+1]`，修完剔除后应该改成"跟画面裁剪"，避免长 hold 顶出场景时被压扁。

## 复现步骤

1. 打开 `Build/InfinityCreating.exe`（或编辑器 Play）。
2. `A` 关掉自动播放，等 `BLOM/ENCORE` 的 3.2s 长 hold（或任意 >0.5s 的 hold）。
3. 按住不放：约 0.4s 后整条消失，但 combo/分数仍在增加。
