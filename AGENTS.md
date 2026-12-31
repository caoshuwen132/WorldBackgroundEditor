# WorldBackgroundEditor 维护指南

适用于《缺氧》模组「世界背景编辑器」v1.8.0。下文的游戏内部实现以 Windows Steam build 766861 为准。先按任务定位到相关代码。只有接口变化或行为对不上时才需要重新检查游戏程序集。

## 从哪里改

| 需求 | 入口 | 同步检查 |
|---|---|---|
| 自动高度、固定高度、中子质边框 | WorldBackgroundEditor.cs — HeightOptions.FirstSpaceRow、Boundary.BorderRow、Flatten | test.ps1 的逐格断言，尤其是正负号和上下限 |
| 新开关、选项颜色、默认值 | WorldBackgroundEditor.cs — HeightOptions，NativeOptions.cs — Open、Pair、ChoiceColor | 保存、取消、恢复默认、旧版 JSON、中文和英文 |
| 基地菜单按钮、排序 | BackgroundTools.cs — BackgroundMenu | 分类切换、全局搜索、网格和列表视图 |
| 鼠标预览、框选、拖地图 | BackgroundTools.cs — BackgroundTool | 单击、反向拖动、离开地图、切换工具 |
| 蓝图、图标、搜索 | BackgroundPicker.cs — Open、Add、SearchEntry、ApplyChoice | 游戏刚启动时首次打开，切回普通建筑 |
| 修改实际区域、保存与重载 | BackgroundTools.cs — BackgroundEdit.Paint、Overlay | 区域数组、模拟消息、纹理、存档四者一致 |

## 编译与测试

在仓库根目录用 PowerShell 7 执行。需要 Windows .NET Framework 4.x 的 csc.exe 和本机游戏文件。把下面路径换成本机 Managed 目录。两个脚本均支持 ONI_MANAGED。编译用游戏自带的 Harmony、Unity、TMP 和 Newtonsoft.Json，不依赖 PLib。编译器较旧，沿用现有 C# 语法。新增 .cs 文件时把它加入 build.ps1 的编译参数。

~~~powershell
$env:ONI_MANAGED = 'E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
./build.ps1
./test.ps1
~~~

测试会加载 DLL。修改源码后，请用新 PowerShell 进程重新编译和测试，避免使用已加载的旧程序集。编译产物在 WorldBackgroundEditor/WorldBackgroundEditor.dll。test.ps1 能执行几何、配置、搜索、排序等逻辑并检查部分 IL 和签名，无法运行 Unity 场景、模拟线程与真实输入。

## 生成阶段与运行阶段

1. 新地图按单颗星球的局部坐标处理。ProcGenGame.WorldGenSimUtil.DoSettleSim 调用 SaveSim，之后才关闭模拟。Boundary.Transpiler 在写入 WorldDetailSave.globalWorldSeed 之后读取局部变量 0 的 SimSaveFileStructure.worldDetail，并调用 Apply。这时区域列表已生成。更新游戏后要同时核对注入点、局部变量类型和模拟网格生命周期。只匹配字段名不能证明 IL 仍然兼容。
2. 原版的 Space、Surface 都可能标为 ProcGen.SubWorld.ZoneType.Space。原版泰拉配置可看 StreamingAssets/worldgen/worlds/SandstoneDefault.yaml 和 subworlds/space 下的 YAML。AtSurface 与相邻区域按多边形分配，距离 1 指相邻区域。
3. 中子质对应 SimHashes.Unobtanium。BorderRow 看左右最外列各自最长的连续段，要求至少两格且未延伸至地图顶端。取较高的有效段上方第一行，无有效段时回退到面积法。Grid.ElementIdx 依赖模拟内存，勿在主菜单或模拟关闭后读。
4. Y 轴向上。FirstSpaceRow 返回第一行太空的 Y。自动模式用基准行减 Offset，正数让分界线下移。固定模式用顶部减 FixedHeight。高度边界至少给两侧各留一格。游戏在整数格点采样，所以切线是第一行太空 Y 减 0.5。Flatten 裁剪地表多边形，原太空在新线以下的部分借用附近陆地区域类型。火箭内部、全太空或无太空地图跳过。
5. 手动编辑使用星群全局坐标。用 activeWorld.WorldOffset 和尺寸裁剪，验证 Grid.IsActiveWorld，跳过火箭内部。矩形两端均包含，四边向外扩半格。SaveLoader.Instance.clusterDetailSave.overworldCells 的后写区域覆盖先写区域。只移除被完全覆盖且带 CSW.WorldBackgroundEditor.Painted 或旧版 CSW.FlatSpace.Painted 标记的旧编辑，保留原始多边形和部分重叠区域。
6. Paint 修改 worldZoneTypes，把太空编码为字节 255，其他区域用枚举值，传给 SubworldZoneRenderData.InitSimZones(byte[])，然后调用 OnActiveWorldChanged 重绘。仅更新纹理会造成显示和判定不一致。当前每次有效框选都重建全图字节数组，保持在 OnDragComplete 提交，避免在每帧或每个格子调用。大量部分重叠编辑可能增加存档体积。

## 原版菜单与蓝图的易错点

- Mod.OnLoad 调用 base.OnLoad 后读取设置。PlayerPrefs 键为 CSW.WorldBackgroundEditor.Options，未找到时依次尝试 CSW.FlatSpace.Options 和当前目录的 config.json。保存后写入新键。保留 staticID CSW.WorldBackgroundEditor。默认自动拉平与编辑均开启，自动基准为中子质边框，偏移为 0。旧版 Height、PaintEnabled 和 RemoveEnabled 有迁移逻辑。原来两个编辑开关只要有一个开启，合并后就开启。
- PlanScreen.CreateButton 会为其他分类准备共享按钮。判断 ActiveCategoryToggleInfo.userData 中的 HashedString("Base")，配合 BuildingGroupScreen.SearchIsEmpty。GlassExteriorWallConfig.ID 优先，ExteriorWallConfig.ID 兜底。SortButtons 会移动原生按钮，之后需要重新排序。ClearButtons 清理自定义对象。
- 蓝图复用原生的 FacadeSelectionPanel 预制体。先 screen.Show(true)，再读原版 FacadeSelectionPanel 和材料面板。首次显示前它们可能尚未由 Awake 创建。曾因提前缓存空引用并写回原面板，导致下一次点击普通建筑在 ProductInfoScreen.ConfigureScreen 崩溃。保留原版引用，搜索只在本模组面板打开时转接，退出时还原隐藏的控件。
- CollapseInfo(PointerEventData) 有一个参数。曾因反射按零参数调用出现 TargetParameterCountException。现用 BindExpansion 绑定 ToggleExpandedInfo(bool)。遇到新的反射错误，先看方法签名和完整调用栈。
- 新增背景时，按相同下标修改 zones、elements、zh、en。elements 只决定图标，实际区域取 zones。搜索词经 SearchUtil.Canonicalize 处理。同步测试用例中的数量和名称，确认游戏在目标 DLC 下有对应元素和纹理。当前 biomeIdx 取现有同类区域的首项，没有时用 0。
- 背景工具借用 DigTool 的框选资源。切换工具时临时设置 ignoreToolChangeMessages 和 configuring，在 finally 恢复。保留原生右键处理，按下即退出会破坏拖动地图。当前版本由 PlayerController.UpdateDrag 判定移动超过 6 像素或按住超过 0.3 秒，PlanScreen.OnKeyUp 通过 ConsumeIfNotDragging 处理短按。

## 快速查游戏接口

以下命令在本机只读查询程序集。先设置 ONI_MANAGED。遇到同名重载，先按参数类型或数量筛选。

~~~powershell
$m = $env:ONI_MANAGED
foreach ($dll in 'Assembly-CSharp.dll','Assembly-CSharp-firstpass.dll','0Harmony.dll') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $m $dll))
}
$flags = [Reflection.BindingFlags]'Instance,Static,Public,NonPublic,DeclaredOnly'
[ProductInfoScreen].GetMethods($flags) |
    Where-Object Name -Match 'ConfigureScreen|CollapseInfo|ToggleExpandedInfo' |
    ForEach-Object ToString
$method = [ProcGenGame.WorldGenSimUtil].GetMethod('SaveSim',$flags)
$method.GetMethodBody().LocalVariables | Select-Object LocalIndex,LocalType
[HarmonyLib.PatchProcessor]::GetOriginalInstructions($method) |
    ForEach-Object ToString | Select-String 'globalWorldSeed|overworldCells' -Context 3,3
~~~

发生异常时先复制 Player.log 再重启，后续异常可能只是第一次失败的结果。优先找第一条 WorldBackgroundEditor 警告并对照实际加载的版本。

~~~powershell
$log = "$env:USERPROFILE\AppData\LocalLow\Klei\Oxygen Not Included\Player.log"
Select-String -Path $log -Pattern 'WorldBackgroundEditor|Exception|ERROR' -Context 1,5
~~~

## 真机回归与打包

- 在一次新的游戏进程中，先打开基地的建造背景，再选普通砖块和干板墙，再回到背景工具。验证原生搜索、蓝图高亮、切换分类、右键平移与退出。分别检查两项开关的四种组合。
- 用测试存档比较中子质、面积、固定高度及正负偏移。检查多星球边界、火箭内部、单格和反向框选、重复覆盖。保存并重载后检查背景和实际太空判定，不能仅凭截图推断气体或光照行为。
- 修改版本时更新 WorldBackgroundEditor/mod_info.yaml。完全退出游戏后再替换本地 DLL，保留原配置和存档。不要同时启用创意工坊版和本地版。打包只含以下三个文件，不带游戏程序集、旧 DLL、配置、个人日志或备份。

~~~powershell
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$folder = New-Item -ItemType Directory -Path (Join-Path $stage 'WorldBackgroundEditor') -Force
Copy-Item WorldBackgroundEditor/WorldBackgroundEditor.dll,WorldBackgroundEditor/mod.yaml,WorldBackgroundEditor/mod_info.yaml -Destination $folder.FullName
Compress-Archive -Path $folder.FullName -DestinationPath WorldBackgroundEditor.zip -Force
~~~

