# Infinity/Creating 1.8.0 · ICE 画布与旧版演出

## ICE 编辑器

- 可以直接在画布上选择、移动和变换图片、文字与 Proxy。对象管理器支持图层浏览、隐藏、锁定和增删。
- Ctrl+P 打开参数模板与多轨组合预设，可按倍率插入。新增颜色选择、批量运算、时间缩放、工作区记忆和性能显示。
- 修正预览画面越过画布边界覆盖时间轴的问题。

## 游玩与谱面兼容

- 修正高 velocity 下视觉校准偏移被放大的问题。实际判定时钟不变。
- 支持连续反色 `fx_inv`、CRT 系列、`PIXELIZED_CUSTOM_SHADER` 像素化配置，并调整波形位移、坐标循环及 Proxy 后处理顺序。CRT 为近似实现。
- `uimode=1` 切换 2.0.0 风格界面。`changeskin=4` 独立切换音符皮肤，需要开启 `ENABLE_SKIN_CHANGE`。修正旧版长条主体遮住头尾的问题。旧版粒子尚未接入。

## 下载与升级

完整解压 **InfinityCreating-1.8.0-win64.zip** 后运行 InfinityCreating.exe。升级前请备份 Charts、Save 和自行添加的 Content。SHA256SUMS.txt 提供校验值。

发行包不含原版或 Mod 导出贴图。旧版完整外观需要自行提供兼容素材，包括 Content/Play/Legacy200 下的轨道、音符和字体贴图，以及原有 Content/Play 下的基础素材。具体用法见压缩包内 docs/GIMMICK-EDITOR.md。
