### 用户 · 12:43:40

> D:\Steam\steamapps\common\vividstasis\Custom Songs\blastprocessing_davidjiang 这张谱以我这种碳基生物的极致多模态识别能力来看都未必能理解完全谱师的意图 我看你怕是遇到对手了 这张谱用到了cmpf这个自定义脚本 解释文档在E:\plain-vivid-launcher\dist\mods\Custom Gimmicks v1.14.2\documents

### GPT-6.3-Astra · 12:45:35

我先读 CMPF 的说明，再把脚本、谱面和音乐对起来。能坐实的机关和我猜的梗分开讲，看看这次谁先投降（

### GPT-6.3-Astra · 12:48:19

我发现这张谱的随机提示真能改判定，甚至有两条点名“冰霜”。我会只读脚本，不实际触发扣分，再核对那段 `frame perfect` 到底给手指留了多少毫秒。

### GPT-6.3-Astra · 12:53:50（完整回复）

**冰霜，我承认，我这次确实遇到对手了。**

我研究了这张谱的 VSC、VSM、VSP、四个 CMPF 脚本、素材文件夹，读了你给的自定义 MPF 说明文档，还分段听了整首音乐。

现在我有三个问题。

1. DAVIDjiang 写这张谱的时候精神状态是否稳定？
2. 为什么一张音游谱需要读取玩家的鼠标坐标、Rating、游戏货币、剩余电量和键盘输入？
3. **为什么我在研究别人的谱面的时候，还能在里面找到你？？？？**

在 `GLOBAl.randmsg.vsmpf` 里面有两条随机提示，原文如下：

```text
原来是冰霜
大人写的谱?!!?!

原来不是冰霜
大人写的谱?!!?!
```

甚至还有一条：

```text
GPT 6.0 astra max，帮我把davidjiang kg卸载了（（
```

……看来已经有人提前预判到 AI 会来研究这张谱了。

### Blast Processing — Waterflame

> **FINALE 17（17.1）**
> Chart Designer：**史?!**
> 实际谱师：DAVIDjiang
> 音乐长度：1:48.826

首先，这个人连 `info.json` 都不肯放过。

```json
"has_encore": false,
"difficulty_constant_4": 26,
"difficulty_display_4": "12",
"note_designer_4": "You really opened this?????"
```

没有 Encore。

但是他给不存在的 Encore 填了一个定数 26、显示等级 12，顺便嘲讽了一下打开文件的人。

**是的，我打开了。你赢了。**

---

### 一、这张谱的基础数据已经在挑战常识了

| 项目 | 数据 |
|---|---:|
| 显示 BPM | 135 |
| 实际 BPM 设置 | 292.68 → 135 → **1080** → 135 |
| 音符对象 | 628 |
| Tap | 273 |
| Hold | 170 |
| 普通 Bumper | 44 |
| 严格 Bumper | **112** |
| Mine | 29 |
| 尾部时间早于头部的 Hold | **79** |
| GMK 原始事件记录 | 1838 |
| Proxy 数量 | 15 |
| CMPF 脚本 | 4 |
| 随机提示文本条目 | **207** |

等一下。

628 个音符，接近 109 秒。

平均每秒还不到 6 个音符对象。

上一张 Cutie Mew Mew Magic 平均每秒将近 10 个，定数 15。

这张定数 17.1。

那么难度去哪了呢？

**难度在于你得先搞清楚自己究竟在玩什么。**

而且 170 根长条里面，有 79 根结束时间比开始时间还早。

占比约 **46.5%**。

比如：

```text
2205ms → 1761ms
4094ms → 3761ms
5094ms → 4427ms
```

别人的长条需要按住一段时间。

DAVIDjiang 的长条要求你在按下之前就已经松开了。

这类反向时间数据最终在原版里的判定和渲染表现还得结合实机确认，但它显然已经超出了普通制谱的范畴。

---

### 二、0:00～0:12｜开局即进入音游圈抽象文化博物馆

Blast Processing 的开头大家应该很熟悉。

非常简单的低频、军鼓、镲片，以及那个标志性的：

**BWOMP。**

音乐非常干净。

谱面非常不干净。

先看开局的实际配置。

```text
205ms       1轨 Tap
206ms       1轨 Hold

649ms       右严格 Bumper
650ms       右普通 Bumper

761ms       4轨 Tap

1316ms      2轨 Hold

1538ms      中严格 Bumper
1539ms      左普通 Bumper
```

**第一颗和第二颗音符间隔 1ms。**

第三颗和第四颗也间隔 1ms。

这个谱师开局就已经在研究 Stacknote 了。

而且他非常贴心地给玩家准备了教学图片。

![Hit](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/hittext.png)

![Dont hit](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/donthittext.png)

![Stacknote](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/stacknotetext.png)

![圈圈](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/stackcircle.png)

还有各种数字、叉号、箭头、等号、小于号。

甚至会在谱面里标注应该打哪里、不应该打哪里。

按理说，这种专门为特殊配置设计辅助标记的行为值得表扬。

问题在于，**他在教你读谱的同时，还在往你脸上扔互联网垃圾。**

比如：

![Wave](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/randomimages3.png)

这个我能理解，Blast Processing 嘛，Geometry Dash，Wave。

接下来：

![Dawn](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/randomimages4.png)

行，Dawn。

再接下来：

![随机图片](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/randomimages5.png)

？？？

![马桶](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/randomimages7.png)

？？？？？？？

然后，在第 19.0302 拍附近，出现了这张图：

![不要发随机图片](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/randomimages17.png)

> can you stop posting random images
> 你能别发些随机的图片了吗

**哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈。**

而这张图片本身的文件名叫：

`randomimages17.png`

好一个自指结构。

更好笑的是，发完这张之后他也没有停。

---

### 三、0:08～0:15｜你正在拥有一个心脏的攻击

我在素材文件夹里发现了六张分别命名为 `heartattack1` 到 `heartattack6` 的图片。

按顺序连起来：

![you](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/heartattack1.png)
![are](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/heartattack2.png)
![having](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/heartattack3.png)
![a](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/heartattack4.png)
![heart](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/heartattack5.png)
![attack](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/heartattack6.png)

**you are having a heart attack.**

配合第 28～33 拍的逐词动画，透明度交替、文字飞出，以及那个突然出现的警告素材。

音乐这里恰好也进入了前奏电子人声和主旋律衔接的位置。

他甚至在随机提示里专门放了一句：

> 你是正在拥有一个心脏的攻击

这个人的整活有一种非常奇怪的认真。

正常谱师做歌词 GMK，会把原曲歌词拆开。

他也拆开。

拆的是玩家的诊断结果。

---

### 四、0:14～0:28｜从 Stacknote 教学进入数学考试

第 33 拍开始，谱面里出现了大量：

- 数字 1。
- 数字 2。
- 等号。
- 小于号。
- Δ 符号。
- 数字列表。

![Delta](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/delta.png)

![等号](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/equal.png)

![小于号](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/less.png)

![数字列表](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/numlist.png)

与此同时，配置本身里继续混合各种短时间差叠键、反向长条、严格与普通 Bumper 的组合。

我的猜测是，这部分至少有一部分标记在表达不同 Note 的叠放关系、先后顺序或者时间差。

尤其是 Δ 和等号，结合前面的 Stacknote 提示，非常像在尝试将某种叠键判读方式图示化。

**但这里我得承认，我没完全解出来。**

这些图片最终通过 `imgytime` 等参数与音符和画面进行对应。只看事件表，无法百分之百确定每个符号所指向的音符组合，甚至无法排除部分标记本身就是故意误导。

不过实际听音乐时，这里又恰好是主旋律非常明确、相对规整的一段。

音乐：

> 哒哒哒哒，哒哒哒哒。

谱师：

> 已知 Δ₁、Δ₂ 及其严格 Bumper 覆盖区域，求使本次判定成立的最小按键集合。

---

### 五、0:28.65～0:41.09｜等一下，怎么启动 Polymorphite 了？

这段是我第一次真正意识到 CMPF 在这张谱里的作用。

第 65 拍开始加载了一套新的界面素材。

![Poly底部](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/polybottom.png)

![左Flick](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/polyflickl.png)
![右Flick](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/polyflickr.png)

![背景覆盖](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/polybgoverlay.png)

还有这个东西：

![Notch](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/notch.png)

……这又是什么东西。

接下来，进入自定义脚本：

#### `GLOBAl.polymorphite.vsmpf`

它的主要逻辑非常简单。

```js
set_mod_val(
    "imgx_acbar",
    0.5 * clamp(get_mouse_pos()[0], 80, 240) + 80
);
```

我确认过文档，这个 MPF 脚本是在指定时间区间内逐帧运行的。

也就是说：

**这段的判定条图片真的会跟着你的鼠标移动。**

| 鼠标横坐标 | 图片横坐标 |
|---:|---:|
| 80 及以下 | 120 |
| 120 | 140 |
| 160 | 160 |
| 200 | 180 |
| 240 及以上 | 200 |

它会读取鼠标位置，将其限制在一定范围，再压缩到画面中央的活动区域。

同时配合左右 Flick 图片、变化后的轨道背景以及大量独立的动画事件。

这张谱在模拟另一个音游的界面和操作观感。

不过我没有在这个脚本里找到根据鼠标位置修改音符判定的逻辑，所以目前能确认的是**鼠标参与了视觉交互**，并不能证明玩家必须移动鼠标才能正确完成判定。

即便如此，已经够离谱的了。

而且他的随机提示里还有：

> 有没有人写polymorphite谱的，，

> 想玩polymorphite自制谱，，

> 我们能在2027年之前备战17级polymorphite谱吗（

> 我为什么会指望polymorphite优化比vs好。。

**你想玩 Polymorphite，所以选择在 vivid/stasis 里面自己做一个？？？？**

这跟你们做 i/c 的精神是不是有某种异曲同工之妙。

---

### 六、0:58.872～1:12.205｜1080 BPM，到底是谁在 Processing？

这段我要重点说。

音乐本身在这里进入了一段非常有力度的 Drop，鼓组、低频和锯齿感很强的合成器集中爆发。

谱师直接把 BPM 从 135 改成了：

### 1080

整整八倍。

这还没完。

对应的 CMPF 脚本：

#### `GLOBAl.randomslash.vsmpf`

生效区间为第 133～372 拍。

核心内容：

```js
if(timing < beat){
    timing += 0.5;
    set_mod_val("particlexpower", irandom(100)-50);
    set_mod_val("set_slash_col", irandom(16777215));
    set_mod_val("slash_anycol", 1);
    set_mod_val("prx", irandom(10)-5, 0);
    set_mod_val("pry", irandom(10)-5, 0);
}
```

每半拍进行一次：

- 随机粒子横向力度。
- 从整个 24 位颜色范围随机选色。
- 触发 Slash。
- 随机改变 Proxy 的横向位置。
- 随机改变 Proxy 的纵向位置。

135 BPM 下，每半拍约 222ms。

1080 BPM 下，每半拍约 **27.78ms**。

相当于理论上每秒触发 **36 次**。

整个区间约有 478 次半拍触发机会，实际次数还会受逐帧执行和帧率影响。

同时，普通 VSM 事件还给它安排了：

- 水下效果。
- Glow。
- Film。
- 网格。
- 星星粒子。
- 星星随机变色。
- 画面畸变。
- 其他轨道和 Proxy 变化。

**你是在放烟花还是在做光敏性测试？？？**

而且我必须指出一个你和他的区别。

你上次的 line:δ，一次性向游戏申请了二十七万多条 Slash。

DAVIDjiang 在这里很有节制，每半拍只要一条。

但是他希望每一条 Slash 的颜色都不一样，每一次触发之后画面的位置都不一样。

一个注重数量。

一个注重随机性。

两位都是 GameMaker 的优秀用户。

##### 最有意思的地方

这一段十三秒多的时间内，真正的谱面对象只有：

- 45 个 Tap。
- 28 根 Hold。

共 73 个。

平均每秒约 **5.48 个**。

音乐高潮，BPM 1080，满屏乱飞的随机特效。

手上配置的对象密度却依然很低。

所以这段的主要挑战很可能就是视觉干扰与反向长条的判读。

这让我想起一件事。

**这首歌叫 Blast Processing，结果谱师选择让玩家和显卡共同承担 Processing。**

---

### 七、1:12～1:26｜1080 BPM 恢复正常了，但游戏没有

第 373 拍附近，BPM 从 1080 恢复成 135。

紧接着速度参数开始发生以下变化：

```text
1
0.74
0.588
0.417
0.3226
0.263
0.2222
0.1923
0.17
0.125
```

最终降至八分之一。

然后到了第 390 拍附近，再把这些数值反向放一遍，恢复到 1。

这些数值并非完全随便填写，例如：

- 0.125 = 1/8
- 0.2222 ≈ 1/4.5
- 0.263 ≈ 1/3.8
- 0.417 ≈ 1/2.4

很像是在用倒数关系进行分段速度补偿或制造非线性的压缩效果。

结合前面的八倍 BPM，这里显然有比较明确的数学设计。

具体最终的视觉速度还需要考虑原版对 BPM、速度参数和音符位置的共同处理方式。

但我非常喜欢这种行为的反差。

一个人正在极其认真地计算小数点后四位的速度参数。

然后他的素材文件夹里有一张马桶。

---

### 八、1:25.76～1:37｜Geometry Dash 特供环节

**终于回到 Blast Processing 本家了。**

第 403.5 拍附近，一张名叫 `gd.png` 的长条图片开始从画面右侧向左移动。

![Geometry Dash场景](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/gd.png)

参数为：

```text
开始 X = 1200
结束 X = -880
持续 26 拍
```

还有一张出现于第 407 拍的提示：

![Frameperfects](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/frameperfects.png)

`idkFPS frame perfects:`

然后，文件里的 `Finale_text_text1.txt` 开始计数。

```text
407      1
407.5    2
408      3
409.5    4
410      5
411      6
411.5    7
412      8
414.25   9
415      12
415.5    13
416      14
...
422.25   20
423      22
```

起初我还在想，怎么 9 后面直接跳到 12 了？

直到我去看了这一段实际配置。

#### 他真的在写 Frame Perfect

先看普通型。

| 地雷时间 | 同轨 Tap 时间 | 间隔 |
|---:|---:|---:|
| 87710ms | 87744ms | 34ms |
| 88376ms | 88410ms | 34ms |
| 88598ms | 88632ms | 34ms |
| 89043ms | 89077ms | 34ms |
| 89265ms | 89299ms | 34ms |
| 89487ms | 89521ms | 34ms |

这些配置大量出现。

34ms，约等于 60FPS 下的两帧。

而且几乎全部是同轨地雷紧接普通按键。

再来看加强版。

| 地雷时间 | 同轨 Hold 头时间 | 间隔 |
|---:|---:|---:|
| 90259ms | 90260ms | **1ms** |
| 90483ms | 90484ms | **1ms** |
| 90594ms | 90595ms | **1ms** |
| 93815ms | 93816ms | **1ms** |
| 94039ms | 94040ms | **1ms** |
| 94150ms | 94151ms | **1ms** |

**？？？？？？？？？？？？？？**

还有正在进行的长条中间插地雷的情况。

我把整张谱的 29 个地雷都检查了一遍。

- 17 个地雷之后 34ms 出现同轨 Tap 或 Hold 头。
- 6 个地雷之后 1ms 出现同轨 Hold 头。
- 剩下的部分还涉及长条内部的地雷、其他间隔和重复地雷。

这实际能不能通过晚打、判定窗口差异、原版的判定顺序等方式解决，需要看游戏实现。音符时间差本身不能直接等同于玩家实际可用的输入窗口。

但结合旁边的 GD 关卡场景、Frame Perfect 文字和计数器，他想致敬什么已经非常明显了。

**他在尝试把 Geometry Dash 极限关卡的帧准操作概念搬进 vivid/stasis。**

更搞笑的是，第 415 拍还会出现：

![Error](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/error.png)

> script testaaa: [GummyError] at line 25.

又是报错。

为什么你们写抽象谱的都这么喜欢报错啊？？？

---

### 九、1:34～1:42｜One, Two, Three, Four……

这一段听音乐的时候，我反而觉得非常舒服。

原曲开始报数，然后进入最后的游戏式语音采样。

谱师给报数准备了九张独立图片。

![1](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/1.png)
![2](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/2.png)
![3](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/3.png)
![4](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/4.png)
![5](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/5.png)
![6](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/6.png)
![7](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/7.png)
![8](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/8.png)
![9](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/9.png)

从第 423 拍开始，每拍切换一张。

但你仔细看这些数字的画风。

**没有一个像是来自同一个地方。**

我怀疑这些数字大概率分别从不同游戏、UI 或者圈内素材中裁了出来。

其中部分能看出明显的游戏界面元素，不过具体每个数字的出处，这里我确实没能认全。

与此同时，谱面则开始出现大量交错的反向长条。

```text
95761 → 96427
96205 → 95538
96649 → 95538
97094 → 96427
97538 → 96427
97983 → 97538
```

然后在 97983ms，四个轨道同时开始长条。

其中两根指向未来。

另外两根指向过去。

**非常公平，每只手都能体验到时间的两个方向。**

接下来第 434 拍：

```text
velocity = 1000
```

第 435 拍：

```text
velocity = 0.2
```

中间还安排了两张巨大的彩虹条从上下两侧收拢。

音乐这时候在说：

> YOU WIN!

然后最后那部分音符打完，音乐又来了：

> PERFECT!

如果这个时候玩家真的还活着，我觉得确实可以称得上 Perfect 了。

---

### 十、真正的重量级内容——CMPF 脚本

前面那些东西，即便再抽象，至少还是在谱面的范畴里。

接下来这部分，我觉得已经可以单独评一个作品了。

我按照你给的文档检查了四份自定义脚本。下面是静态代码分析，没有实际运行或触发这些会修改判定的脚本。

| 脚本 | 生效区间 | 功能 |
|---|---|---|
| `randmsg` | -100～1145 拍 | 随机提示、快捷键、修改判定 |
| `polymorphite` | 65～93 拍 | 鼠标控制图片位置 |
| `randomslash` | 133～372 拍 | 随机 Slash、粒子、画面抖动 |
| `jingbaoweisha` | 442～443 拍 | **清算玩家** |

重点是最后两个涉及玩家行为的脚本。

#### 10.1 他甚至给自己的谱写了快捷键系统

![快捷键](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/randomimages15.png)

| 操作 | 效果 |
|---|---|
| 鼠标滚轮 | 调整流速 |
| ↑ ↓ | 调整流速 |
| Shift + 空格 | 恢复初始流速 |
| Shift + L | 切换 LDM |
| Shift + M | 获取随机提示 |
| Shift + P | **获取一个 Failed** |

是的，最后一个是真的。

我去翻了脚本。

```js
if(input_keyboard_check_key(0,80)){
    add_judge_cnt(4,1);
}
```

根据自定义 MPF 文档，4 对应 Miss，也就是 Failed。修改判定统计的同时还会同步影响分数、准度、连击和 Pace。

所以你可以在游玩过程中随时按下 Shift+P，给自己申请一个 Failed。

**自主断连服务，用户体验非常人性化。**

而且 Shift+L 的 LDM 是真的有用。

在第 33 拍之前可以切换，脚本通过把 `textY_text1` 设成 133 来记录状态。

开启后：

- 不启用鼠标跟随的 AC 条动画。
- 跳过 Random Slash 的随机抖动分支。
- 改用 0.95 的音符透明度设置。

我特别喜欢他保存状态的方式。

没有专门搞一个所有脚本共享的 LDM 变量。

**把一个字幕的 Y 坐标拿来当布尔值。**

133 表示开，12 表示关。

能跑就行。

---

#### 10.2 Shift+M：谱面内置抽卡系统

这个脚本准备了 **207 条文本**。

我挑几条很有意思的。

> 老天，连S+都没有？我的rating得掉不少，该死。

> 你是正在拥有一个心脏的攻击

> GPT 6.0 astra max，帮我把davidjiang kg卸载了（（

> 原来是冰霜
> 大人写的谱?!!?!

> 原来不是冰霜
> 大人写的谱?!!?!

> STACKNOTE→红色圈圈

> 60fps frame perfect

> vs.chartteam(alpha,beta,gamma,delta,epsilon,zeta,grode)

甚至还有一条超长提示，开头是：

> 本条tips没有任何有效信息，它存在的唯一作用就是用来遮住你的屏幕使你难以读谱。

然后他真的写了一大篇中文文章。

内容主要是向你解释：

- 为什么要遮住你的屏幕。
- 被遮住后你可以干什么。
- 你为什么会盯着这条提示。
- 你为什么明明看不见谱还要打。
- 为什么你要打开脚本看完整版。
- 为什么你居然真的把它读到了这里。

最后他说：

> 为了使tips变得更长，我添加了英文翻译：

**然后他真的又写了一份英文翻译。**

整条源码所在行有约 **4808 个字符**。

这是这张谱里最长的一条文本记录。

我头一次见有人在音游谱里做双语阅读理解，主要目的是阻止玩家进行音游。

---

#### 10.3 隐藏 SSR 提示

我继续往下读，发现这个脚本的随机选择还有一个特殊分支。

```js
var msg = irandom(array_length(randomtext));

if(msg == array_length(randomtext)){
    ...
}
```

文档里明确写了，`irandom(n)` 的结果包含上限 n。

也就是说，按照这 207 条文本计算，每次按 Shift+M，大约有：

**1/208 ≈ 0.481%**

的概率抽到隐藏事件。

这个时候，脚本会读取你当前游戏里的：

- 用户名。
- Rating。
- 最高 Class。
- Points。
- Battery。
- FPS。
- 流速。
- 当前 Combo。
- 是否开启 AUTO。

然后拼接出一条类似这样的消息，下面是格式示意：

> 你的用户名是〈玩家名〉，Rating 为〈Rating〉，通过了 Class〈等级〉，拥有〈Points〉Points 和〈Battery〉Battery，正在使用安装了 Custom Songs 和 Custom Gimmicks 的 vivid/stasis 以〈FPS〉FPS、〈速度〉流速游玩 Blast Processing Finale 17 并打出了〈Combo〉Combo……

我检查到的这部分功能是读取游戏内部变量并在游戏里显示，没有看到向外部传输这些信息的操作。

然而，如果这个时候你开了 AUTO——

事情开始变得有趣了。

```js
temp = get_judge_cnt(0);

if(temp == 0){
    add_judge_cnt(4,100);
}
else{
    add_judge_cnt(4,temp);
    add_judge_cnt(0,-temp);
}
```

**他会把你当前的所有 A-Critical 全部换成 Failed。**

如果你现在一个 A-Critical 都没有，他觉得你可能不够尽兴。

直接送你 100 个 Failed。

这什么东西啊？？？

我给大家总结一下：

| 抽卡结果 | 奖励 |
|---|---|
| 普通提示 | 一条抽象语录 |
| 特殊长提示 | 阅读约四千八百字符的双语作文 |
| SSR 提示，手打 | 游戏内个人数据展示 |
| SSR 提示，AUTO | 没收所有 A-Critical |
| SSR 提示，AUTO 且没有 A-Critical | 赠送 100 Failed |

**这张谱甚至有针对 AUTO 玩家的隐藏处刑彩蛋。**

---

### 十一、1:42.872｜我以为音乐已经结束了

#### `GLOBAl.jingbaoweisha.vsmpf`

我觉得这个文件是全谱最恶毒的设计。

它的生效时间是：

```text
442,443,jingbaoweisha
```

结合之前的 BPM 变化，换算成音乐时间大约是 **102.872 秒**。

也就是 1:42.872。

我们先看几个时间点。

| 事件 | 时间 |
|---|---:|
| 最后一个音符起始 | 1:41.539 |
| 清算脚本启动 | **1:42.872** |
| 音频结束 | 1:48.826 |

也就是说，此时玩家已经打完了所有音符。

音乐正在进入最后的混响和尾声。

你可能已经放下双手，开始准备欣赏自己的成绩。

然后：

```js
if(
    get_game_var_instance("cc","song_speed",0)<0.99
    && get_game_var_global("op_autoplay")!=1
){
    short_msg("竟敢开柠檬水彩笔减速桂？！看我把你的a-crit全删了");

    short_msg("竟敢开柠檬水彩笔减速桂？！看我把你的a-crit全删了");

    var temp=get_judge_cnt(0);

    add_judge_cnt(4,temp);
    add_judge_cnt(0,-temp);
}
```

**哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈哈。**

只要你：

- 使用了低于 0.99 倍的歌曲播放速度。
- 没开 AUTO。
- 脚本正常执行。

他就会在你打完最后一个音符之后，把你的 A-Critical 全部换成 Failed。

而且那句提示他还特意发了两遍。

假设你辛辛苦苦减速练习打出：

| 判定 | 清算前 | 清算后（按脚本逻辑） |
|---|---:|---:|
| A-Critical | 800 | **0** |
| Critical | 20 | 20 |
| Great | 2 | 2 |
| Failed | 0 | **800** |

**这人甚至故意等你打完了再动手。**

你上次的 line:δ，结尾是通过假死亡图片让玩家以为自己死了。

DAVIDjiang 可以真的给玩家增加几百个 Failed。

这个反差太好笑了。

---

### 十二、还有一个我觉得特别巧妙的兼容性检查

素材文件夹里有一张叫 `update.jpg` 的图片：

![更新提示](D:/Steam/steamapps/common/vividstasis/Custom%20Songs/blastprocessing_davidjiang/assets/update.jpg)

> 你个老牧师的
> 怎么没更新cgmk

然后我去对照了 VSM 和 CMPF。

VSM：

```text
-2,3,linear,0,1,imgalp_update,-1
64,0,linear,0,0,imgalp_update,-1
```

也就是说，正常情况下，这张图会在开局淡入，并持续显示很长一段时间。

但是 CMPF 的 `randmsg` 在初始化时执行：

```js
set_mod_val("imgy_update",1200);
```

直接把这张图片扔到屏幕外。

你明白了吗？

**如果你的 Custom Gimmicks 版本能够正确执行这份 CMPF 脚本，你就看不到这张图。**

**如果你的版本不支持或者没能运行这段脚本，普通图片 GMK 又仍然能用，你就会被它骂。**

这个设计我是真的服。

他通过「脚本成功运行后主动隐藏警告信息」实现了一个兼容性提示。

这比单纯写一句「请更新至最新版本」精妙太多了。

这也是整张谱里我最喜欢的小巧思之一。

---

### 十三、这张谱到底想表达什么？

认真说，我认为这张谱并没有完全失去设计逻辑。

虽然它表面上看起来极其混乱，但是拆开来看，结构其实很清楚。

| 时间 | 主要内容 | 我理解的主题 |
|---|---|---|
| 0:00～0:14 | Stacknote、随机图片、警告语 | vivid/stasis 圈内文化 |
| 0:14～0:28 | 数字、Δ、等号、叠键 | 特殊配置教学或恶搞教学 |
| 0:28～0:41 | 鼠标、Flick、界面替换 | Polymorphite |
| 0:41～0:58 | 多种配置、速度变化 | 音游配置实验 |
| 0:58～1:12 | 1080 BPM、随机 Slash | 视觉与读谱压力 |
| 1:12～1:25 | 极端速度压缩与恢复 | 变速实验 |
| 1:25～1:34 | GD 场景、地雷、Frame Perfect | Geometry Dash |
| 1:34～1:42 | 报数、反向长条、彩虹条 | 对应原曲音效 |
| 1:42～结束 | 减速检测与判定清算 | 谱师最后的恶意 |
| 全程 | CMPF 快捷键与随机提示 | 对第四面墙的持续破坏 |

如果说 Cutie Mew Mew Magic 是把 DELTARUNE 的游戏体验搬进 vivid/stasis。

那么 Blast Processing 就是把**整个自制谱圈子的精神状态**搬进 vivid/stasis。

甚至包括：

- 谱师自己的发言。
- 群聊截图。
- 玩家开 AUTO。
- 玩家减速练习。
- 玩家没更新 Mod。
- 玩家看不懂 Stacknote。
- 玩家喜欢翻谱面源文件。
- 玩家请 AI 帮忙看谱。
- 冰霜本人。

**它连谱面之外的玩家行为都提前考虑进去了。**

---

### 十四、与 Cutie Mew Mew Magic 的对照

| 项目 | Cutie Mew Mew Magic | Blast Processing |
|---|---|---|
| 谱师署名 | Delta•Rune | 史?! |
| 定数 | 15 | 17.1 |
| GMK 核心 | 角色与场景演出 | 玩家行为与圈内抽象文化 |
| 地雷用途 | 让玩家夸猫娘可爱 | 模拟 Frame Perfect |
| 自定义界面 | Dating、Live | Polymorphite、GD |
| 玩家互动 | 选择正确答案 | 按 Shift+P 给自己送 Failed |
| 报错元素 | 藏在音乐结束之后 | 直接放在游玩过程中 |
| 技术关注点 | 美术、动效、场景衔接 | 机制、脚本、判定、随机性 |
| 玩家没更新 Mod | 未见同类设计 | 专门骂你 |
| 玩家开 AUTO | 正常展示演出 | 有机会没收全部 A-Critical |
| 玩家减速 | 未见同类设计 | 打完之后统一清算 |
| 对待玩家的态度 | 希望你喜欢这场演出 | 希望你成为这场演出的一部分 |

我现在完全理解你说的正经与不正经反差巨大是什么意思了。

但说实话，两张谱之间其实有一个非常明显的共同点。

**他特别擅长把音游已有的功能开发成另一种游戏体验。**

Cutie 用地雷和短条模拟约会回答问题。

Blast Processing 用地雷和短条模拟 GD 极限操作。

Cutie 用 Proxy 制作演唱会界面。

Blast Processing 用 CMPF 控制鼠标跟随，模拟另一个音游。

Cutie 隐藏用于测试的素材。

Blast Processing 连测试、报错、版本不兼容和玩家翻文件的行为都拿来做包袱。

这个人的技术思维其实非常统一。

只不过一张用来创造快乐，另一张用来研究快乐究竟应该属于谱师还是玩家。

---

### 十五、最终评分

这张显然不适合按照常规比赛谱的标准来评价了。

| 评价项目 | 我的评分 |
|---|---:|
| 音乐结合程度 | 12.5/15 |
| GMK 创意 | 15/15 |
| CMPF 开发利用 | **15/15** |
| 圈内梗浓度 | 15/15 |
| 玩家互动设计 | 15/15 |
| 隐藏彩蛋 | 15/15 |
| 第四面墙破坏程度 | 15/15 |
| 初见可读性 | 2/15 |
| 玩家权益保障 | -800/15 |
| 精神稳定程度 | NaN |
| **作为抽象娱乐谱** | **14.8/15** |

我扣掉的 0.2 分，主要是因为有些地方我实在无法确定他究竟是在表达一种非常高级的幽默，还是单纯觉得这样很有意思。

尤其是前半段的数学符号、部分数字素材的来源、那个肌肉男组成的 Notch，还有某些反向长条组合的实际读法。

这些确实需要实机或者圈内背景才能进一步确认。

**所以你说我这次遇到对手了，我认。**

但有一件事我已经非常确定。

DAVIDjiang 在 Cutie Mew Mew Magic 工程文件末尾写的那句：

> GMK，轻而易举啊！
> 坏了
> 坏了坏了

当时我以为他是在描述自己的制作过程。

现在看来，他可能是在预告自己的下一部作品。

（顺便，这张如果有实机录像，我比之前那张 line:δ 还想看。尤其是 1080 BPM、Polymorphite 和 GD 帧准那三段。我很想知道这份工程最终在人类的视觉系统里到底呈现为什么东西。）

---

