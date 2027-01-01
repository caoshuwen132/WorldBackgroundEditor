# 世界背景编辑器 · World Background Editor

《缺氧》模组 · v1.14.2 · Windows · 最低游戏版本 766861

[下载可安装的 ZIP](https://github.com/caoshuwen132/WorldBackgroundEditor/releases/latest/download/WorldBackgroundEditor.zip) · [更新记录](https://github.com/caoshuwen132/WorldBackgroundEditor/releases) · [English](#english) · [AI 与开发者指南](AGENTS.md)

给太空和地下分别换一张图，或在「基地」菜单里画出自己的太空分界线。**Ctrl+F8 换图只影响画面。「建造背景」和「拆除背景」会改变实际太空判定并写入存档。** 大范围编辑前建议另存一份。

## 安装与升级

1. 下载上方的 `WorldBackgroundEditor.zip`。GitHub 自动生成的 Source code 压缩包需要自行编译。
2. 将其中的整个 `WorldBackgroundEditor` 文件夹解压到 `文档\Klei\OxygenNotIncluded\mods\Local`，确认 DLL 和两个 YAML 文件直接位于该文件夹内。
3. 在模组列表中启用「世界背景编辑器」并重启游戏。旧名为「水平太空分界线」，从 v1.8.0 起使用新 ID。升级前停用旧版，避免同时启用本地版和[创意工坊旧版](https://steamcommunity.com/sharedfiles/filedetails/?id=3865791994)。

## 换图与调整

进入存档按 **Ctrl+F8**。切换标签，点「新版」使用自定义图片，点「原版」恢复游戏画面。各页分别保存图片、目录、位置、缩放和不透明度。

| 标签 | 内置范例 | 默认不透明度 | 可保留或覆盖 | 默认目录 |
|---|---|---|---|---|
| 太空背景 | 星环、极光 | 100% | 背景星球 | `Backgrounds/Space` |
| 地下背景 | 幽铃蕨林、金苔密林 | 25% | 打印舱布景 | `Backgrounds/Underground` |

| 星环 · Rings | 极光 · Aurora |
|---|---|
| ![星环](WorldBackgroundEditor/Backgrounds/Space/Rings.png) | ![极光](WorldBackgroundEditor/Backgrounds/Space/Aurora.png) |
| **幽铃蕨林 · Bell Ferns** | **金苔密林 · Golden Moss** |
| ![幽铃蕨林](WorldBackgroundEditor/Backgrounds/Underground/Grotto.png) | ![金苔密林](WorldBackgroundEditor/Backgrounds/Underground/Crystal.png) |

- **更换图片目录**设置当前页的浏览目录。左右箭头只切换该目录内的图片。**更换图片**可直接选择本地 PNG、JPG 或 JPEG。单张上限 32 MiB、2400 万像素，单边不超过 8192 像素及设备纹理上限。
- **跟随屏幕**以视口为基准。**固定地图**以原版星空网格或当前星球为基准。100% 缩放时等比铺满，超出部分裁切。正偏移向右、向上。「重置位置和大小」也会恢复该页默认不透明度。
- 点击「保存并关闭」或再次按 **Ctrl+F8**。图片设置由本机所有存档共用，原图需保留在原路径。加载失败会尝试内置范例。关闭模组选项里的「局内背景窗口」会禁用快捷键，已保存的背景仍会显示。
- 地下各生态区共用一张图。建造和拆除时，图片会跟随区域轮廓变化。地下上沿有约 0.65 格的渐暗过渡。

**GPU 蒙版**会在首次使用适合的地下图片时自动自检。带透明通道的 PNG、超出纹理预算的视口或自检失败时使用几何蒙版。两种路径都支持不透明度滑条。已在 2560×1600 的 Direct3D 11 环境验证启用，其他设备的性能可能不同。

## 地图生成与手动编辑

- **自动拉平背景**仅影响新地图。默认对齐中子质边框，也可按太空面积计算或指定从地图顶部往下的固定格数。自动模式下正偏移使分界线下移，负偏移使其上移。
- **建造与拆除背景**共用一个开关。在「基地」菜单的玻璃背景墙之后选择「建造背景」，可从蓝图栏选择砂岩、森林、冰原、海洋、沼泽、铁锈、油田或岩浆。选择「拆除背景」将区域改为太空。
- 左键单击或拖动框选，右键拖动地图，单击右键退出。无需材料或复制人施工。

<img src="preview.png" width="480" alt="建造与拆除背景工具">

下载完整源码后，在本机打开 [Preview.html](Preview.html) 可预览图片构图。预览页不模拟游戏中的地形遮挡。

## English

[Download the installable ZIP](https://github.com/caoshuwen132/WorldBackgroundEditor/releases/latest/download/WorldBackgroundEditor.zip) for Oxygen Not Included on Windows, build 766861 or later. Extract the enclosed `WorldBackgroundEditor` folder into `Documents\Klei\OxygenNotIncluded\mods\Local`. Disable older copies, including the Workshop version, enable this mod and restart. The mod ID changed in v1.8.0.

**Press Ctrl+F8 in a colony** to edit Space and Underground separately. Choose Custom or Original. Space defaults to Rings at 100% opacity. Underground defaults to Bell Ferns at 25%. Each tab lets you keep or hide the planet or printing pod scenery.

- **Change folder** sets the directory for the arrow buttons on that tab. **Choose image** loads a local PNG or JPEG. Keep the file in place. Limits are 32 MiB, 24 megapixels and 8192 pixels per side, subject to the device texture limit.
- **Screen** follows the camera. **Map** anchors the image to the native star plane or the active asteroid. Zoom, move and blend either layer. Reset also restores default opacity. Save with Ctrl+F8 or Save and close. Disabling the Wallpaper panel shortcut keeps your saved images visible.
- Local image settings are shared across saves and only affect visuals. Underground rendering automatically tests a GPU stencil and falls back to geometry for images with alpha, unsupported viewports or failed probes.
- **Flatten new maps** aligns the boundary with the neutronium borders, preserves approximate space area or uses a fixed height from the top. Positive offsets lower the boundary.
- **Base → Paint / To space** changes actual space classification and persists in the save. Back up your colony first. Click or drag to edit, right-drag to pan and right-click to exit. No materials or labor are needed.

## 编译与测试 / Build and test

Windows · PowerShell 7 · .NET Framework 4.x · [维护指南 / Developer guide](AGENTS.md)

设置 `ONI_MANAGED` 指向本机游戏目录。Set this path to your own installation. Game assemblies are excluded.

~~~powershell
$env:ONI_MANAGED = 'E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
./build.ps1
./test.ps1
~~~

Open [Preview.html](Preview.html) locally with the complete source tree to preview the four bundled images. Unity rendering, input and save/load behavior require in-game verification.
