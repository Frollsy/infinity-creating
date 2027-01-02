# Infinity/Creating 1.8.1 · 开场卡与旧版粒子

## 开歌前，先看看创作者

从选曲界面进入游玩时，开场卡会展示曲绘、曲名、曲师、BPM、难度，以及当前难度的谱师和曲绘画师。署名从 info.json 读取，缺失时显示横线。

入场动画完整播放后，画面停稳再加载谱面和音频。静止展示约两秒，加载较慢时会延长，准备好后再淡出。开场卡不可跳过，ICE 试玩和重新开始仍直接进入游玩。

## 旧版演出与 ICE 预览

- 提亮旧版轨道光柱，保留透明度为零时关闭以及谱面的淡出控制。
- `uimode=1` 切换旧版击中粒子。`bgparticles200=1` 让背景菱形和蒙版星星显示原色，设为 0 恢复曲绘蒙版。渐变星星仍按谱面配色。
- ICE 跳拍时重建最近两秒的星星运动，暂停定位也能看到星星。随机分布可能与连续播放略有差异。

## Windows x64

下载 **InfinityCreating-1.8.1-win64.zip**，完整解压后运行 InfinityCreating.exe。升级前请备份 Charts、Save 和自行添加的 Content。SHA256SUMS.txt 提供校验值。

公开发行包不含原版或 Mod 导出贴图。使用旧版外观时，请保留本地兼容素材。新增粒子贴图位于 `Content/Play/Legacy200/`，包括 sp_lg_diamonddust_0 至 3 和 sp_lg_noteparticle_0 至 4 的 PNG 文件。
