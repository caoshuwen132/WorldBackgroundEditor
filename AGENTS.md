# WorldBackgroundEditor 维护指南

适用于《缺氧》模组「世界背景编辑器」v1.14.18。下文的游戏内部实现以 Windows Steam build 766861 为准。先按任务定位到相关代码。只有接口变化或行为对不上时才需要重新检查游戏程序集。

## 从哪里改

| 需求 | 入口 | 同步检查 |
|---|---|---|
| 自动高度、固定高度、中子质边框 | WorldBackgroundEditor.cs — HeightOptions.FirstSpaceRow、Boundary.BorderRow、Flatten | test.ps1 的逐格断言，尤其是正负号和上下限 |
| 新开关、选项颜色、默认值 | WorldBackgroundEditor.cs — HeightOptions，NativeOptions.cs — Open、Pair、ChoiceColor | 保存、取消、恢复默认、旧版 JSON、中文和英文 |
| 基地菜单按钮、排序 | BackgroundTools.cs — BackgroundMenu | 分类切换、全局搜索、网格和列表视图 |
| 鼠标预览、框选、拖地图 | BackgroundTools.cs — BackgroundTool | 单击、反向拖动、离开地图、切换工具 |
| 蓝图、图标、搜索 | BackgroundPicker.cs — Open、Add、SearchEntry、ApplyChoice | 游戏刚启动时首次打开，切回普通建筑 |
| 修改实际区域、保存与重载 | BackgroundTools.cs — BackgroundEdit.Paint、Overlay | 区域数组、模拟消息、纹理、存档四者一致 |
| 快捷键、标签、滑条 | Wallpaper.Controls、WallpaperPanel.cs | 控件复用、切换标签、取消和保存 |
| 切图与路径 | Wallpaper.Layer、ImagePicker.cs | 两个目录、中文路径、连点、异步加载失败 |
| 星球与星空 | Wallpaper.Render、Planet、OrbitPlanet | 遮挡、低不透明度、火箭舱和原版恢复 |
| 地下图层 | Underground.cs、GpuMask.cs、PodVista.cs | 局部刷新、打印舱轮廓、几何回退 |

调整模组选项布局时，同步检查 NativeOptions.cs 的 PanelHeight、ContentY、FooterY 和 test.ps1 的底部间距断言。开启自动拉平并选择自动加减时说明文字最多，检查末行与三个按钮的间距。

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
5. 手动编辑使用星群全局坐标。用 activeWorld.WorldOffset 和尺寸裁剪，验证 Grid.IsActiveWorld，跳过火箭内部。矩形两端均包含，四边向外扩半格。SaveLoader.Instance.clusterDetailSave.overworldCells 的后写区域覆盖先写区域。Overlay 只精简带 CSW.WorldBackgroundEditor.Painted 或 CSW.FlatSpace.Painted 标记的矩形。删除完全覆盖的记录，裁去完整被覆盖的边，合并区域类型和 biomeIdx 一致且顺序安全的相邻矩形。保留原始多边形。
6. Paint 在 OnDragComplete 提交，更新 worldZoneTypes。Encode 复用完整字节数组，太空为 255，其他区使用枚举值，再调用 InitSimZones。RefreshRegion 更新原版两张 RGB24 纹理的选区，Apply 仍可能上传整张纹理。字段、格式或可读性不符合预期时回退 OnActiveWorldChanged。Underground.Invalidate 标出变化的行及下方一行以更新阴影。不要为纯视觉换图调用 Paint。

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

## 图片设置与加载

- `Wallpaper.Controls` 在 `Game.LateUpdate` 初始化两个图层。`WallpaperPanelEnabled` 只控制 Ctrl+F8，不能阻止图片初始化。`WallpaperPanel.Refresh` 按固定顺序复用按钮与滑条，回调必须在触发时读取当前 Layer。改变控件数量或顺序时检查索引和旧委托绑定。
- PlayerPrefs 的 `CSW.WorldBackgroundEditor.Wallpaper` 和追加 `.Ground` 的键分别保存两页。太空默认星环、100%，地下默认幽铃蕨林、25%，森林原色、48% 调色强度。Layer.Defaults 同时用于构造和无配置初始化。CoverPlanet 和 CoverPodVista 默认关闭。保留原有 sample/ 文件 ID，Resolve 将四张图映射到 Space 和 Underground 子目录。user/ 用于兼容旧文档目录。外部图片用绝对路径，个人路径不进仓库。
- `ImagePicker.cs` 调用 Windows 原生对话框。目录按路径和修改时间缓存。箭头使用 75 ms 延迟合并连续选择。CheckHeader 先检查尺寸，UnityWebRequestTexture 只加载本地 file URI。Selection 是预览目标，Options.File 是确认过的选择，异步保存使用快照。Pump 在主线程提交新纹理，切图、选原版和退出时要处理待加载请求。
- `Preview.html` 使用仓库内的相对路径。更换范例时同步检查文件、Resolve、两个标签、默认值、预览页和 test.ps1。

## 原版渲染与补丁

### 太空

`TerrainBG.LateUpdate` 的 Transpiler 只替换 starsPlane 对应的五参数 DrawMesh。以网格顶点计算范围，原版 bounds 用于剔除，不能拿它或地图高度裁剪星空。保留原位置、图层、队列。低于 100% 不透明度时先画原版星空。

背景天体有两条路径。`ParallaxBackgroundObject.LateUpdate` 的 DrawMesh 处理视差天体。`OrbitalObject.RenderEveryTick` 的 world 类别包含 backgroundEarth，必须同时过滤 activeSelf 比较和 SetActive 入参。不要跳过轨道、事件更新或屏蔽 POI。

### 地下

`Underground.Postfix` 从活动世界 worldZoneTypes 生成按 y 排序的非太空、非火箭舱横条。PatchRows 局部更新，世界或数组变化时重建。格子正上方是太空时，地下侧 0.65 格使用 Shade 渐暗。

地下页新配置 HideBiomes=true、BiomePreset=1，旧版 JSON 缺失字段保留原有语义。Enabled 独立控制图片，HideBiomes 为 true 时，BiomePreset=-1 使用 BaseRGB 纯色，0–7 使用 BackgroundPicker.ZoneAt 的原版生态。BiomeBackdrop 使用 BiomeTints 分别保存八种生态色，-1 读取 zoneColours。原版颜色与索引副本不随调色改变。TintStrengths 按预设独立保存 0–100，默认 48%，0 时跳过着色。调色盘、RGB 和还原按钮共用 side，选预设不改变 editing 状态，BiomeColor 从原版 images 数组读取所选切片，在 CPU 以 30/59/11 亮度权重调色并保留 alpha，原版材质通过属性块读取副本。Scan 缓存活动世界可着色格的 RGB 偏移和各生态首个视差索引，跳过太空、火箭舱与索引 255。切预设只改私有纹理缓冲；世界、区域数组、源纹理 updateCount 变化或编辑后重建。BiomeColor.Slices 按纹理切片缓存原始像素（最多 8 MiB），按颜色和强度判断是否需要重新上传。RenderRetry 在异常后按 1、2、4、8、16、30 秒退避，成功后重置。仅拦截 worldPlane 的八参数 DrawMesh，在独立属性块绑定两张区域纹理副本，保留原版着色、尺寸和视差。禁止写入原始区域数据。编辑后调用 Invalidate。仅 Solid 在 0% 时提交底色蒙版，生态调色不绘制方格覆盖层。GPU 先写底色，再用 RGB 通道混合图片和阴影，修改底色和不透明度需重新合成。几何路径在图片裁剪时用独立的 baseMesh 绘制完整底色。图片关闭、未加载或不透明度为零时仍允许单独绘制底色。ColorPalette 使用 HSL 色板和亮度条，ColorDrag 处理点按和拖动。WallpaperPanel.Pick 同步 RGB 滑条且不触发反向回调，ClearControls 释放调色纹理。WallpaperPanel.Channel 实时更新 StoredColor 和色块。RGB 滑条追加在四个图片滑条和固定索引的调色强度滑条后，独立显示 0–255，收起时保留颜色。控件追加在共享按钮后，切换标签时调整底部按钮位置。

1. `PodVista` 跟踪 Vista.OnSpawn 中 anchorToPrintingPod 的 VistaLayers。打开时有地下图层才生成蒙版，OutlineMask 将主体轮廓向外扩 3 像素并补边，ProtectedBounds 同比例扩大映射范围。GPU 和几何路径共用输出，原版 border 材质保持不变。关闭时无论图片和底色状态都隐藏 mask、layers、border。兼容旧键 CoverPodVista，true 代表关闭。切回或清理时恢复。只提高渲染队列不能可靠解决遮挡。
2. `GpuMask.TryDraw` 使用 UI/Default 和独立 ARGB32、24 位深度模板 RenderTexture。写入地下范围、清除打印舱区域、绘制原图与边缘渐变，最后由 Sprites/Default 在队列 2502 绘制。几何路径与 GPU 路径只能有一个提交画面。
3. **相机易错点**。baseCamera 提供视口与投影信息。提交时沿用 TerrainBG 的 drawLayer，交给所有符合条件的相机绘制。本机记录为 layer 0、camera mask 1073741824。若强制要求主相机包含该层，会在探针前误回退。
4. 首次使用合适图片时执行 8×8 读回探针。透明通道 PNG、超出设备或 900 万像素预算的视口、探针失败时回退几何蒙版。返回几何时 geometryStale 触发重建。BuildMask 持有拓扑，MapVertices 在铺满时只改 UV。`Game.OnCleanUp` 释放材质、网格、纹理、请求和缓存。研究目录的独立 HLSL 仅用于实验，实际运行无需 Unity 编辑器或另装着色器。
5. `research/README.md` 记录原型和实际实现差异。自动化测试能验证坐标、数据与探针判定，不能替代显卡读回和实际画面检查。

## 实机验证与排错

完全重启游戏，进入存档，选择内置地下图片并保持不透明度大于 0。检查最新一次运行的日志。

~~~powershell
$log = Join-Path $env:USERPROFILE 'AppData/LocalLow/Klei/Oxygen Not Included/Player.log'
Select-String -Path $log -Pattern 'WorldBackgroundEditor|Exception|Shader error' | Select-Object -Last 30
~~~

| 日志 | 含义 |
|---|---|
| Starting GPU probe | 开始自检，仍需查找下一条结果 |
| GPU stencil probe passed | 探针通过并提交首帧。查看后续日志确认是否回退 |
| Using geometry | 当前素材或视口不适用，按原因检查 |
| GPU mask unavailable | 本局停用 GPU，保留异常信息再检查几何路径 |
| Hiding orbital planet | 轨道星球开关生效 |
| Pod vista masks | 检查识别到的布景数量及隐藏的精灵数量 |

- 已在 Windows、游戏 build 766861、Direct3D 11、2560×1600 的 v1.14.1 日志中确认 GPU 启用。不能据此推断其他设备兼容性或帧率收益。
- 测试内置图、透明 PNG、改目录、快速切图立即保存、删除图片、切回原版和读档。检查两个标签的控制互不串用，低不透明度时星球和打印舱覆盖行为正确。
- 测试缩放、平移、窗口大小变化、不同星球和火箭舱。切回不透明 JPG 后核对 GPU 恢复。测试新地图自动高度、框选和恢复背景，检查保存并重载后的太空判定。
- 先开基地工具再选普通建筑，检查排序、搜索、蓝图高亮、右键平移和单击退出。保留旧设置及存档，避免同时启用两个来源的模组。

## 打包与发布

先更新 mod_info.yaml、README 和本指南中的版本号，再运行 build.ps1 和 test.ps1。发行 ZIP 只有一个顶层文件夹和七个文件。显式列出四张范例可避免打包个人图片。不要加入游戏程序集、旧 DLL、测试日志、备份、用户配置或 research。

~~~powershell
$stage = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$folder = Join-Path $stage 'WorldBackgroundEditor'
$files = @(
    'mod.yaml','mod_info.yaml','WorldBackgroundEditor.dll',
    'Backgrounds/Space/Rings.png','Backgrounds/Space/Aurora.png',
    'Backgrounds/Underground/Grotto.png','Backgrounds/Underground/Crystal.png'
)
foreach ($file in $files) {
    $dest = Join-Path $folder $file
    New-Item -ItemType Directory -Path (Split-Path $dest) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path 'WorldBackgroundEditor' $file) -Destination $dest -ErrorAction Stop
}
Compress-Archive -Path $folder -DestinationPath WorldBackgroundEditor.zip -Force
Get-FileHash WorldBackgroundEditor.zip -Algorithm SHA256
~~~

GitHub Release 的标签应对应源码提交和 mod_info.yaml。上传 WorldBackgroundEditor.zip 后复查 latest 下载链接和哈希。GitHub 和 Steam 创意工坊是独立发布目标。
