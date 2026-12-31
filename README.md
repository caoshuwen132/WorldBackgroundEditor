# 世界背景编辑器 · World Background Editor

[下载模组 / Download ZIP](https://github.com/caoshuwen132/WorldBackgroundEditor/releases/latest/download/WorldBackgroundEditor.zip) · [旧版创意工坊 / Legacy Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3865791994) · [English](#english)

《缺氧》模组，原名「水平太空分界线」。从 v1.8.0 起使用新的模组 ID。升级时请先停用旧版。新建地图时可以自动拉平太空与地表的分界线。也可以保留原始地图，在游戏里手动绘制或拆除背景。

<img src="preview.png" width="480" alt="建造背景与拆除背景示意图 / Painting and removing biome backgrounds">

## 安装与使用

下载上方的 **WorldBackgroundEditor.zip**，将其中的 WorldBackgroundEditor 文件夹解压至 `文档\Klei\OxygenNotIncluded\mods\Local`。在游戏的模组列表中启用并重启。已订阅创意工坊版本时，请避免同时启用本地版本。

- **自动拉平背景**只影响新地图。默认对齐中子质边框，也可按原始太空面积计算，或从顶部向下指定固定格数。自动调整值为正时分界线下移，为负时上移。
- **建造与拆除背景**共用一个开关。在「基地」菜单的玻璃背景墙后选择「建造背景」，从蓝图栏选择砂岩、森林、冰原、海洋、沼泽、铁锈、油田或岩浆。选择「拆除背景」可将选区改为太空。
- 左键单击或拖动框选，右键拖动地图，单击右键退出。手动修改立即生效，无需材料或复制人施工。

**编辑会改变实际太空判定并随存档保存。** 大范围编辑前建议另存一份。

## English

World Background Editor (formerly Flat Space Boundary) is an Oxygen Not Included mod. Version 1.8.0 uses a new mod ID. Disable the previous version before upgrading. Level the space boundary when generating a new map or keep the original layout and edit individual regions during play.

Extract the WorldBackgroundEditor folder from the release ZIP into `Documents\Klei\OxygenNotIncluded\mods\Local`. Enable the mod and restart the game. Avoid enabling the local and Workshop versions together.

- **Flatten new maps** aligns the boundary with the neutronium side borders by default. Alternatively, preserve the approximate area of space or specify a fixed height from the top. A positive offset lowers the boundary, and a negative offset raises it.
- **Paint & remove** enables two tools after the glass background wall in the Base menu. Select **Paint** and choose one of eight biome blueprints, or select **To space** to remove the background.
- Left-click or drag to edit. Right-drag to pan and right-click to exit. No materials or labor are required.

**Edits change space classification immediately and persist in the save.** Make a backup before large edits.

## 本地编译与测试 / Build and test

Windows · PowerShell 7 · .NET Framework 4.x · Oxygen Not Included (build 766861)

[AI 与开发者维护指南 / Developer guide](AGENTS.md)

将环境变量 `ONI_MANAGED` 设为游戏的 Managed 目录。游戏程序集不随源码分发。

Set `ONI_MANAGED` to the game's `OxygenNotIncluded_Data\Managed` folder. Game assemblies are not included. Run from the repository root.

```powershell
$env:ONI_MANAGED = 'E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
./build.ps1
./test.ps1
```

The tests cover geometry, settings and game API bindings. In-game UI and save/load behavior require manual verification.

