# 美术资源规格（给画师 / 给未来的自己）

> 目标：游玩界面走 **VS 原版风**（320×180 逻辑网格、块状 note），选曲界面走 **纯黑简约 UI + 鼠标导航**。
> 下面所有尺寸都写成「原版像素 → 6× 导出」，因为现在 Unity 里的坐标系就是 **1 世界单位 = 1 原版像素**（相机 ortho 90，画面 320×180）。

---

## 0. 单位换算

| | 数值 |
|---|---|
| 逻辑画布 | **320 × 180**（和 GameMaker 原版一致） |
| Unity 相机 | 正交，size 90，中心 (160, 90) → 屏幕正好是 320×180 |
| 1 原版像素 = 1 世界单位 | 在 1920×1080 下 **×6**，1600×900 下 ×5 |
| 所以 | 原版 23px 宽的 note → 1080p 下 138px |

**导出建议**：按表里的「6×」尺寸出 PNG（1080p 用），4K 就再 ×2。导入时我会把 PPU 设成 6，素材会自动对回逻辑网格。

---

## 1. 游玩界面（世界空间，320×180 网格）

布局常量（代码里就是这些数，见 `PlayfieldView.cs`）：

```
4 条键轨 x = 126, 149, 172, 195      （轨宽 23）
3 条 bumper 缝 x = 137.5, 160.5, 183.5  （骑在轨与轨之间，左右各吃半条轨）
判定线 y = 144（原版坐标，从上往下）→ Unity 里 y = 36
可视高度 144（判定线到顶）
```

| 素材 | 原版尺寸 | 6× 导出 | 说明 |
|---|---|---|---|
| `note_chip` | **23 × 7** | 138 × 42 | 普通 note，铺满一条轨 |
| `note_hold_body` | **9 × 8**（竖向平铺） | 54 × 48 | 长条主体，**可 9-slice 竖向拉伸**，左右各留 1px 透明 |
| `note_hold_cap` | 23 × 7 | 138 × 42 | hold 头/尾端帽（可复用 note_chip） |
| `note_bumper_L` | **46 × 7** | 276 × 42 | 骑在 1/2 轨之间；字母在**左端**（现在的贴图就是这样的） |
| `note_bumper_M` | 46 × 7 | 276 × 42 | 骑在 2/3 轨之间 |
| `note_bumper_R` | 46 × 7 | 276 × 42 | 骑在 3/4 轨之间；字母镜像到**右端** |
| `note_mine` | **15 × 15** | 90 × 90 | 键位地雷 |
| `note_mine_bumper` | 46 × 7 | 276 × 42 | bumper 地雷（可以只做一层红色叠加） |
| `judgeline` | **104 × 3** | 624 × 18 | 判定线，可带很淡的外发光（额外 624×48 也行） |
| `lane_bg`（可选） | 92 × 144 | 552 × 864 | 整个轨道的底图，纯黑为主 |
| `lane_separator` | **1 × 144** | 6 × 864 | 轨道分隔线，竖向平铺 |
| `judge_text_*` | 64 × 16 | 384 × 96 | 5 张：ACRIT / CRIT / GREAT / GOOD / MISS |
| `hit_flash` | 23 × 7 | 138 × 42 | 命中闪光，5 种颜色（按判定） |
| `combo_digit_0..9` | 8 × 12 | 48 × 72 | 连击数字，也可给一张 sprite sheet |

**风格提示**：原版 note 是**实心色块 + 极窄高光**，几乎没有圆角；bumper 是「字母 + 斜纹条」。底色纯黑，判定线是白色细线，除 bumper 的 L/M/R 三色（蓝/品红/红）之外不要引入别的彩色。

**动画（可选，按帧给）**：
- `hit_flash_*`：2–3 帧，60→0 透明度（80ms）。
- `bumper_hit_*`：按压时横向微扩 + 变亮（60ms）。

---

## 2. 选曲界面（屏幕空间，1920 × 1080 设计）

纯黑 + 细线 + 一个强调色（建议 #9AD7FF，和现在 bumper 左键同色系）。**全部鼠标操作**：滚轮滚动列表、点击进难度、悬停高亮、右键/ESC 返回。

| 元素 | 尺寸 | 说明 |
|---|---|---|
| `ss_bg` | 1920 × 1080 | 纯黑或极暗噪点/网格，不要大图 |
| `ss_card` | 420 × 120 | 曲目卡片 9-slice；常态 / 悬停 / 选中 三态 |
| `ss_jacket` | 512 × 512 | 曲绘；卡片里裁成 96×96 显示 |
| `ss_diff_badge` | 96 × 32 | 难度胶囊（OPENING/MIDDLE/FINALE/ENCORE 共用一张，用代码染色/打字） |
| `ss_cursor` | 32 × 32 | 鼠标指针（也可隐藏，用系统指针） |
| `ss_scrollbar` | 8 × 240 | 滚动条轨道 + 滑块 |
| `ss_logo` | 480 × 120 | 标题字，可先用文字代替 |
| `ss_back` | 48 × 48 | 返回箭头 |

> 选曲的布局我还没做，等这套尺寸定了我再搭界面；如果你更想直接画「整屏 mockup」，也可以按 1920×1080 出一张，我照着重排。

---

## 3. 导入设置（我来配，你只需按尺寸出图）

- 格式：PNG，带 alpha，**不要预乘 alpha**，不要额外留白/阴影边距（留白会让对位偏）。
- 轴心：全部 **Center**（bumper 也是中心，骑在缝上）。
- Filter：`Point`（像素风）——如果你画的是高分辨率平滑风格，告诉我，我改 Bilinear。
- PPU：6（按 6× 出图时）；若你出 320×180 原尺寸，PPU=1。
- 压缩：None（UI/note 都是小图，别用有损）。

---

## 4. 命名与目录（我会按这个路径读）

```
Content/Play/
  note_chip.png
  note_hold_body.png
  note_hold_cap.png
  note_bumper_L.png / _M.png / _R.png
  note_mine.png / note_mine_bumper.png
  judgeline.png
  lane_bg.png / lane_separator.png
  judge_text_acrit.png … judge_text_miss.png
  hit_flash_acrit.png … hit_flash_miss.png
  combo_digit_0.png … combo_digit_9.png

Content/Select/
  ss_bg.png / ss_card.png / ss_jacket_frame.png / ss_diff_badge.png / ss_scrollbar.png / ss_logo.png
```

（素材现在独立放在游戏根目录 `Content/`；构建时由 `BuildScript` 复制到 exe 同级的
`Build/Content/`，不会嵌入 Unity Resources。）

---

## 5. 需要你拍板的 3 件事

1. **像素风还是平滑风**？现在代码是 `Point` 过滤 + 硬边；如果要平滑/发光，我改 Bilinear + 加一层 glow。
2. **bumper 宽度**：确认是「骑在两轨之间、宽 = 2 条轨（46）」还是「刚好 1 条轨宽（23）」。你之前给我的图是 107×7，按 6× 反推 ≈ 18 原版像素，介于两者之间，先按 46 做，你画的时候可以按 46 出。
3. **选曲要不要曲绘**：要的话我加 `jacket.png` 读取（谱包里已经有），卡片尺寸按上表。
