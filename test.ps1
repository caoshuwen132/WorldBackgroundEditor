$m=if ($env:ONI_MANAGED) { $env:ONI_MANAGED } else { 'E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed' }
$a=[Reflection.Assembly]::LoadFrom("$m/Assembly-CSharp.dll")
$b=[Reflection.Assembly]::LoadFrom("$m/Assembly-CSharp-firstpass.dll")
$f=62
[void][Reflection.Assembly]::LoadFrom("$m/0Harmony.dll")
[void][Reflection.Assembly]::LoadFrom((Resolve-Path WorldBackgroundEditor/WorldBackgroundEditor.dll))
$ErrorActionPreference='Stop'
$ops=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([ProcGenGame.WorldGenSimUtil].GetMethod("SaveSim",$f))
if(@([WorldBackgroundEditor.Boundary]::Transpiler($ops)).Count-$ops.Count -ne 3){throw "patch"}
[void][Reflection.Assembly]::LoadFrom("$m/Newtonsoft.Json.dll")
foreach($old in 0,37){
 $o=[Newtonsoft.Json.JsonConvert]::DeserializeObject(('{"Height":'+$old+'}'),[WorldBackgroundEditor.HeightOptions])
 if(($old -eq 0 -and !$o.UsesBorder) -or ($old -gt 0 -and ($o.Mode -ne 'Fixed' -or $o.FixedHeight -ne $old))){throw 'migration'}
}
foreach($case in @(@(0,0,0,10),@(0,12,12,12),@(0,11,14,14),@(0,13,0,13),@(0,20,20,10),@(1,12,12,19),@(6,12,12,14),@(15,12,12,5),@(1024,12,12,1),@(0,12,12,9,3,0),@(0,12,12,15,-3,0),@(0,12,12,10,0,1),@(0,12,12,7,3,1),@(0,12,12,13,-3,1),@(0,0,0,8,2,0),@(0,12,12,1,1024,0),@(0,12,12,19,-1024,1),@(6,12,12,14,7,1))){
$height,$left,$right,$row,$offset,$basis=$case
$border=[WorldBackgroundEditor.Boundary]::BorderRow(20,20,[Func[int,bool]]{param($i)
 return ($i%20 -eq 0 -and $i -lt 20*$left) -or ($i%20 -eq 19 -and $i -lt 20*$right) -or $i -eq 399
})
$options=[WorldBackgroundEditor.HeightOptions]::new()
if($height){$options.Mode='Fixed';$options.FixedHeight=$height}
$options.Offset=[int]$offset
$options.Basis=[int]$basis
$json=[Newtonsoft.Json.JsonConvert]::SerializeObject($options)
$options=[Newtonsoft.Json.JsonConvert]::DeserializeObject($json,[WorldBackgroundEditor.HeightOptions])
$options.OnOptionsChanged()

$save=[Klei.WorldDetailSave]::new()
foreach($x in 0,10){$y=5+$x;foreach($space in 0,1){$c=[Klei.WorldDetailSave+OverworldCell]::new();$c.zoneType=if($space){'Space'}else{'Forest'};$c.poly=[Delaunay.Geo.Polygon]::new([UnityEngine.Rect]::new($x,($space*$y),10,($y+$space*(20-2*$y))));$save.overworldCells.Add($c)}}
[WorldBackgroundEditor.Boundary]::Flatten($save,$options,$border)

foreach($x in 0..19){foreach($y in 0..19){
 $point=[UnityEngine.Vector2]::new($x,$y)
 $hits=@($save.overworldCells | Where-Object {$_.poly.Contains($point)})
 if($hits.Count -ne 1 -or (($hits[0].zoneType -eq 'Space') -ne ($y -ge $row))){throw "failed $x $y count $($hits.Count)"}
}}
"height $height edges $left/$right passed"
}




# Exercise overlays in the same order as the two native zone rasterizers.
$edits=[Klei.WorldDetailSave]::new()
$list=$edits.overworldCells
$list.Add([WorldBackgroundEditor.BackgroundEdit]::Rectangle('Space',0,0,0,11,11))
foreach($zone in 'Sandstone','Forest','FrozenWastes','Ocean','Swamp','Rust','OilField','MagmaCore'){
    [WorldBackgroundEditor.BackgroundEdit]::Overlay($list,[WorldBackgroundEditor.BackgroundEdit]::Rectangle($zone,0,2,3,8,9))
    [WorldBackgroundEditor.BackgroundEdit]::Overlay($list,[WorldBackgroundEditor.BackgroundEdit]::Rectangle('Space',0,5,5,5,5))
    if($list.Count -ne 3){throw 'overlay replacement'}
    foreach($x in 0..11){foreach($y in 0..11){
        $point=[UnityEngine.Vector2]::new($x,$y)
        $actual=$null
        foreach($region in $list){if($region.poly.Contains($point)){$actual=$region.zoneType}}
        $want=if($x -ge 2 -and $x -le 8 -and $y -ge 3 -and $y -le 9 -and !($x -eq 5 -and $y -eq 5)){$zone}else{'Space'}
        if("$actual" -ne $want){throw "overlay mismatch $x $y $actual $want"}
    }}
}
'8 biome and removal tests passed'

$picker=[WorldBackgroundEditor.HeightOptions].Assembly.GetType("WorldBackgroundEditor.BackgroundPicker")
$search=$picker.GetMethod('SearchEntry',$f)
foreach($language in 'zh','en'){
    $labels=$picker.GetField($language,$f).GetValue($null)
    foreach($i in 0..7){
        $entry=$search.Invoke($null,[object[]]@([int]$i,($language -eq 'zh')))
        $entry.Bind($labels[$i].ToUpper())
        if(!$entry.IsPassingScore()){throw "search $language $i"}
        $entry.Bind('XYZXYZXYZ')
        if($entry.IsPassingScore()){throw 'filter'}
    }
}
foreach($field in 'togglePrefab','toggleContainer','activeFacadeToggles','searchCaches','getMoreButton','showGetMoreButton','searchBarContainer'){
    if(![FacadeSelectionPanel].GetField($field,$f)){throw $field}
}
$record=[FacadeSelectionPanel].GetNestedType('FacadeToggle',$f)
$boxed=[Activator]::CreateInstance($record)
$record.GetProperty('id',$f).SetValue($boxed,'WorldBackgroundEditor_Forest',$null)
if($record.GetProperty('id',$f).GetValue($boxed) -ne 'WorldBackgroundEditor_Forest'){throw 'toggle id'}
'Native facade fields, toggle binding and 16 localized searches passed'

# Check the actual open-instance delegate against this installation of the game.
$expand=$picker.GetMethod('BindExpansion',$f).Invoke($null,$null)
if(!$expand -or $expand.Method.Name -ne 'ToggleExpandedInfo' -or $expand.Method.GetParameters()[0].ParameterType -ne [bool]){throw 'Invalid product sidebar binding'}
$openOps=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($picker.GetMethod('Open',$f))
if($openOps.operand -contains 'CollapseInfo' -or $openOps.operand -notcontains $picker.GetMethod('BindExpansion',$f)){throw 'Picker still uses pointer handler'}
'Product sidebar binding passed'

# First click must activate ProductInfoScreen before looking up its lazily created children.
$names=@($openOps|ForEach-Object {$_.operand.Name})
$show=[array]::IndexOf($names,'Show')
$lookup=[array]::IndexOf($names,'get_FacadeSelectionPanel')
if($show -lt 0 -or $lookup -le $show){throw 'Native panel read before Show'}
foreach($method in 'Open','Close'){
    $instructions=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($picker.GetMethod($method,$f))
    if($picker.GetField('slot',$f) -or $instructions.operand -ccontains 'facadeSelectionPanel' -or $instructions.operand.Name -ccontains 'facadeSelectionPanel'){
        throw 'Native facade reference must not be replaced'
    }
}
$searchMethod=[ProductInfoScreen].GetMethod('SetFacadeSearchFilter',$f)
if($searchMethod.GetParameters().Count -ne 1 -or $searchMethod.GetParameters()[0].ParameterType -ne [string]){throw 'Unexpected search signature'}
'First activation, native reference isolation and search signature passed'


$brush=[WorldBackgroundEditor.BackgroundTool]
$activation=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($brush.GetMethod("Begin",$f))
if($activation.operand.Name -contains "CloseCategoryPanel" -or $activation.operand.Name -notcontains "ActivateTool"){throw 'Unexpected brush activation'}
if([PlanScreen].GetField("ignoreToolChangeMessages",$f).FieldType -ne [int] -or [ProductInfoScreen].GetField("configuring",$f).FieldType -ne [bool]){throw 'Plan menu guard incompatible'}
if($openOps.operand -notcontains 'WorldBackgroundEditor_Space' -or $openOps.operand.Name -notcontains 'SoftCloseRecipe'){throw 'Missing shared picker'}
foreach($event in 'OnMouseMove','OnLeftClickUp'){
    $ops=[HarmonyLib.PatchProcessor]::GetOriginalInstructions($brush.GetMethod($event,$f))
    if($ops.operand.Name -notcontains 'Preview'){throw "Missing preview $event"}
}
'Brush activation and preview event bindings passed'

# Keep both paint and removal on the native drag / short-click path.
foreach($event in 'OnRightClickDown','OnRightClickUp'){
    $handler=$brush.GetMethod($event,60)
    if(!$handler -or $handler.DeclaringType -ne [InterfaceTool]){throw "Brush intercepts $event"}
}
$dragOps=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([PlayerController].GetMethod('UpdateDrag',$f))
$limits=@($dragOps|Where-Object {$_.opcode.Name -eq 'ldc.r4'}|ForEach-Object operand)
if($limits -notcontains [single]36 -or $limits -notcontains [single]0.30){throw 'Native drag thresholds changed'}
$release=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([PlanScreen].GetMethod('OnKeyUp',$f))
if($release.operand.Name -notcontains 'ConsumeIfNotDragging' -or $release.operand.Name -notcontains 'OnUIClear'){throw 'Native right-click changed'}
'Native right mouse handlers, drag thresholds and menu release guard passed'

$default=[WorldBackgroundEditor.HeightOptions]::new()
if(!$default.WallpaperPanelEnabled -or !$default.FlattenEnabled -or !$default.EditEnabled -or $default.Mode -ne 'Automatic' -or $default.Basis -ne 'Border' -or $default.Offset -ne 0){throw 'Defaults'}
foreach($mask in 0..3){
    $legacy=@{PaintEnabled=[bool]($mask -band 1);RemoveEnabled=[bool]($mask -band 2)}|ConvertTo-Json
    $prior=[Newtonsoft.Json.JsonConvert]::DeserializeObject($legacy,[WorldBackgroundEditor.HeightOptions])
    if(!$prior.WallpaperPanelEnabled -or $prior.EditEnabled -ne ($mask -ne 0)){throw 'Migration'}
    $prior.FlattenEnabled=[bool]($mask -band 1)
    $prior.EditEnabled=[bool]($mask -band 2)
    $prior.WallpaperPanelEnabled=($mask -eq 1 -or $mask -eq 2)
    $prior.Offset=-4
    $prior.OnOptionsChanged()
    $snapshot=[WorldBackgroundEditor.HeightOptions].GetField('Current',$f).GetValue($null)
    $json=[Newtonsoft.Json.JsonConvert]::SerializeObject($snapshot)
    if($json -match 'PaintEnabled|RemoveEnabled'){throw 'Legacy keys'}
    $check=[Newtonsoft.Json.JsonConvert]::DeserializeObject($json,[WorldBackgroundEditor.HeightOptions])
    if($check.WallpaperPanelEnabled -ne $prior.WallpaperPanelEnabled -or $check.FlattenEnabled -ne $prior.FlattenEnabled -or $check.EditEnabled -ne $prior.EditEnabled -or $check.Offset -ne -4){throw "mask $mask"}
    if(!$check.FlattenEnabled){[WorldBackgroundEditor.Boundary]::Apply($null);[WorldBackgroundEditor.Boundary]::Flatten($null,$check,0)}
    if(!$check.EditEnabled){
        foreach($zone in 'Forest','Space'){[WorldBackgroundEditor.BackgroundTool].GetMethod('Begin',$f).Invoke($null,@([ProcGen.SubWorld+ZoneType]$zone))}
        foreach($remove in $true,$false){$picker.GetMethod('Open',$f).Invoke($null,@($remove))}
    }
}
'Defaults, four legacy combinations and four shared switch combinations passed'
$color=[WorldBackgroundEditor.HeightOptions].Assembly.GetType('WorldBackgroundEditor.NativeOptions').GetMethod('ChoiceColor',$f)
if($color.Invoke($null,@($true)) -ne '#A44470' -or $color.Invoke($null,@($false)) -ne '#20222C'){throw 'Selected colors'}
'Choice colors passed'


$gate=[WorldBackgroundEditor.BackgroundTool].Assembly.GetType('WorldBackgroundEditor.BackgroundMenu').GetMethod('IsBase',$f)
foreach($category in 'Base','Oxygen','Power','Food','Farming','Plumbing','HVAC','Refining','Medical','Furniture','Equipment','Utilities','Automation','Conveyance','Rocketry','HEP'){
    $id=[HashedString]::new($category)
    foreach($empty in $true,$false){foreach($enabled in $true,$false){
        $visible=$gate.Invoke($null,@($id,$empty,$enabled))
        if($visible -ne ($category -eq 'Base' -and $empty -and $enabled)){throw "category $category"}
    }}
}
if($gate.Invoke($null,@($null,$true,$true))){throw 'No active menu'}
'Base-only filter passed for 16 categories, search and tool states'

$menu=[WorldBackgroundEditor.HeightOptions].Assembly.GetType('WorldBackgroundEditor.BackgroundMenu')
$anchorTest=$menu.GetMethod('UseAnchor',$f)
foreach($order in @(@('Tile','ExteriorWall','GlassExteriorWall','Ladder'),@('GlassExteriorWall','ExteriorWall','Tile'))){
    $last=''
    foreach($id in $order){if($anchorTest.Invoke($null,@($id,($last -eq 'GlassExteriorWall')))){$last=$id}}
    if($last -ne 'GlassExteriorWall'){throw 'Glass wall ordering'}
}
if(!$anchorTest.Invoke($null,@('ExteriorWall',$false)) -or ![PlanScreen].GetMethod('SortButtons',$f)){throw 'Wall fallback or sorting'}
'Glass wall anchor, reversed build order and drywall fallback passed'

$oldEdit=[WorldBackgroundEditor.BackgroundEdit]::Rectangle('Forest',0,2,3,8,9)
$oldEdit.tags=[TagSet]::new([Tag[]]@([Tag]::new('CSW.FlatSpace.Painted')))
$compat=[Klei.WorldDetailSave]::new()
$compat.overworldCells.Add($oldEdit)
[WorldBackgroundEditor.BackgroundEdit]::Overlay($compat.overworldCells,[WorldBackgroundEditor.BackgroundEdit]::Rectangle('Space',0,2,3,8,9))
if($compat.overworldCells.Count -ne 1 -or $compat.overworldCells[0].zoneType -ne 'Space'){throw 'Legacy edit tag'}
if([WorldBackgroundEditor.HeightOptions].Assembly.GetName().Name -ne 'WorldBackgroundEditor'){throw 'Assembly name'}
'WorldBackgroundEditor assembly and legacy edit marker passed'

$wall=[WorldBackgroundEditor.ImageSettings].Assembly.GetType('WorldBackgroundEditor.Wallpaper')
$validate=$wall.GetMethod('ValidSize',$f)
foreach($name in 'Aurora','Rings','Grotto','Crystal'){
    $dir=if($name -in "Rings","Aurora"){"Space"}else{"Underground"}
    $bytes=[IO.File]::ReadAllBytes((Resolve-Path "WorldBackgroundEditor/Backgrounds/$dir/$name.png"))
    if(!$validate.Invoke($null,(,[byte[]]$bytes))){throw "Sample $name"}
    $bytes[18]=255
    if($validate.Invoke($null,(,[byte[]]$bytes))){throw 'oversized image'}
}
$bytes=[byte[]]::new(32)
$bytes[0]=255;$bytes[1]=216;$bytes[2]=255;$bytes[3]=194;$bytes[5]=17;$bytes[7]=4;$bytes[9]=7
if(!$validate.Invoke($null,(,$bytes))){throw 'JPEG dimensions'}
if($validate.Invoke($null,(,[byte[]]@(1,2,3)))){throw 'truncated image'}
$settings=[WorldBackgroundEditor.ImageSettings]::new()
$frame=[UnityEngine.Rect]::new(10,20,160,90)
$r=$settings.Placement($frame,1600,900)
if($r.width -ne 160 -or $r.height -ne 90 -or $r.x -ne 10 -or $r.y -ne 20){throw 'Wallpaper center'}
$settings.Zoom=50;$settings.X=25;$settings.Y=-50
$r=$settings.Placement($frame,100,100)
if($r.width -ne 80 -or $r.height -ne 80 -or $r.x -ne 90 -or $r.y -ne -20){throw 'Wallpaper transform'}
$settings.Zoom=800;$settings.Opacity=-10;$settings.Clamp()
if($settings.Zoom -ne 400 -or $settings.Opacity -ne 0){throw 'Wallpaper bounds'}
foreach($class in [Game],[TerrainBG]){
 if(!$class.GetMethod('LateUpdate',$f)){throw 'Wallpaper hooks'}
}
'Wallpaper sample headers, size limits, hooks and transforms passed'
$sky=$wall.GetNestedType('Render',$f).GetMethod('Transpiler',$f)
$ops=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([TerrainBG].GetMethod('LateUpdate',$f))
$before=@($ops|ForEach-Object { $_.operand })
$argsSky=[object[]]::new(1)
$argsSky[0]=$ops
$after=$sky.Invoke($null,$argsSky)
$changes=@(for($i=0;$i -lt $ops.Count;$i++){if(![object]::Equals($before[$i],$after[$i].operand)){$i}})
if($changes.Count -ne 1){throw 'Expected exactly one star replacement'}
$i=$changes[0]
if($before[$i-6].Name -ne 'starsPlane' -or $before[$i].Name -ne 'DrawMesh' -or $after[$i].operand.Name -ne 'DrawStars' -or $before[$i].ToString().Replace('DrawMesh','DrawStars') -ne $after[$i].operand.ToString()){throw 'Star call signature'}
'Only native starsPlane draw replaced, signature matched'
$points=[UnityEngine.Vector3[]]@(
 [UnityEngine.Vector3]::new(-100,-200,0)
 [UnityEngine.Vector3]::new(200,-200,0)
 [UnityEngine.Vector3]::new(-100,400,0)
 [UnityEngine.Vector3]::new(200,400,0)
)
$skyRect=$wall.GetMethod('SkyRect',$f).Invoke($null,(,$points))
if($skyRect.xMin -ne -100 -or $skyRect.yMin -ne -200 -or $skyRect.xMax -ne 200 -or $skyRect.yMax -ne 400){throw 'Star plane geometry'}
$settings.Reset()
foreach($view in $skyRect,([UnityEngine.Rect]::new(0,150,100,180))){
 $image=$settings.Placement($view,1600,900)
 if([Math]::Min($image.yMax,$skyRect.yMax) -lt 330 -or $image.yMin -gt 150){throw 'Sky clipped above map'}
}
'Star extent and above-map coverage passed'

$under=$wall.Assembly.GetType('WorldBackgroundEditor.Underground')
$picture=$under.GetMethod('HasPicture',$f)
$combo=[WorldBackgroundEditor.ImageSettings]::new()
foreach($base in $true,$false){
 $combo.HideBiomes=$base
 foreach($enabled in $true,$false){
  $combo.Enabled=$enabled
  foreach($loaded in $true,$false){
   foreach($alpha in 0,25,100){
    $combo.Opacity=$alpha
    if($picture.Invoke($null,@($combo,$loaded)) -ne ($enabled -and $loaded -and $alpha -gt 0)){throw 'Independent underground image'}
   }
  }
 }
}
'Independent image and base settings passed'
$rows=$under.GetMethod('Rows',$f)
$zones=[ProcGen.SubWorld+ZoneType[]]::new(24)
$spans=[Collections.Generic.List[UnityEngine.Rect]]::new()
$land=[Enum]::GetValues([ProcGen.SubWorld+ZoneType])|Where-Object {$_ -ne 'Space' -and $_ -ne 'RocketInterior'}|Select-Object -First 1
for($i=0;$i -lt 24;$i++){$zones[$i]=$land}
$zones[8]='Space';$zones[15]='RocketInterior'
[void]$rows.Invoke($null,@($zones,6,1,1,4,2,$spans))
if($spans.Count -ne 4 -or $spans[0].width -ne 1 -or $spans[1].x -ne 3 -or $spans[2].width -ne 2 -or $spans[3].width -ne 1){throw 'Underground cutouts'}
$zones[8]=$land
[void]$rows.Invoke($null,@($zones,6,1,1,4,2,$spans))
if($spans.Count -ne 3 -or $spans[0].width -ne 4){throw 'Restored background'}
if(![TerrainBG].GetField('layer',$f)){throw 'Terrain layer binding'}
$space=$wall.GetField('Space',$f).GetValue($null)
$ground=$wall.GetField('Ground',$f).GetValue($null)
$field=$space.GetType().GetField('Options',$f)
if($field.GetValue($space).File -ne 'sample/Rings.png' -or $field.GetValue($ground).File -ne 'sample/Grotto.png'){throw 'Independent layers'}
'Underground cutouts, repaint and independent defaults passed'
$wall.GetField('Root',$f).SetValue($null,(Resolve-Path WorldBackgroundEditor).Path)
$resolve=$wall.GetMethod('Resolve',$f)
$toId=$wall.GetMethod('Id',$f)
foreach($file in 'Rings','Aurora','Grotto','Crystal'){
    $id="sample/$file.png"
    $path=$resolve.Invoke($null,@($id))
    if(!(Test-Path -LiteralPath $path) -or $toId.Invoke($null,@($path)) -ne $id){throw 'Bundled image path'}
}
$path='C:\图片 文件夹\测试.jpg'
if($resolve.Invoke($null,@($toId.Invoke($null,@($path)))) -ne $path){throw 'External path'}
if(!$resolve.Invoke($null,@('user/old.png')).EndsWith('Images\old.png')){throw 'Legacy path'}
if(!$field.GetValue($space).Enabled -or !$field.GetValue($ground).Enabled){throw 'New defaults'}
$picker=$wall.Assembly.GetType('WorldBackgroundEditor.ImagePicker')
if([IntPtr]::Size -eq 8){
 foreach($entry in @{OpenFile=152;Browse=64}.GetEnumerator()){
  $type=$picker.GetNestedType($entry.Key,$f)
  if([Runtime.InteropServices.Marshal]::SizeOf([type]$type) -ne $entry.Value){throw $entry.Key}
 }
}
'Image paths, defaults and native dialog layouts passed'

$lt=$space.GetType()
$scan=$lt.GetMethod('Scan',$f)
$files=$lt.GetField('Files',$f)
foreach($layer in $space,$ground){
 $scan.Invoke($layer,$null)
 $actual=$files.GetValue($layer)
 if($actual.Count -ne 2 -or !$actual.Contains($lt.GetField('First',$f).GetValue($layer)) -or !$actual.Contains($lt.GetField('Second',$f).GetValue($layer))){throw 'Mixed sample directories'}
}
$folder=$lt.GetProperty('Folder',$f)
$original=$folder.GetValue($ground)
$folder.SetValue($space,(Get-Location).Path)
if($folder.GetValue($ground) -ne $original -or $folder.GetValue($space) -ne (Get-Location).Path){throw 'Shared folder'}
'Separate folder switching passed'
$zones[15]='Space'
[void]$rows.Invoke($null,@($zones,6,1,1,4,2,$spans))
if($spans.Count -ne 5 -or $spans[1].x -ne 3 -or $spans[1].width -ne 1){throw 'Edge span split'}
$zones[15]=$land
[void]$rows.Invoke($null,@($zones,6,1,1,4,2,$spans))
if($spans.Count -ne 2){throw 'Edge removed after paint'}
$shade=$under.GetMethod('Shade',$f)
$values=@(foreach($depth in 0,.16,.32,.48,.65,1){$shade.Invoke($null,@([single]$depth))})
if($values[0] -ne 155 -or $values[4] -ne 255 -or $values[5] -ne 255 -or ($values -join ',') -ne (($values|Sort-Object) -join ',')){throw 'Edge fade'}
"Edge transitions passed: $values"
$vistaPatch=$wall.Assembly.GetType('WorldBackgroundEditor.PodVista')
if(![Vista].GetMethod('OnSpawn',$f) -or [Vista].GetField('vistaLayers',$f).FieldType -ne $vistaPatch.GetMethod('Postfix',$f).GetParameters()[1].ParameterType){throw 'Vista hook'}
$mode=$vistaPatch.GetMethod('Resolve',$f)
foreach($drawing in $true,$false){
 if($mode.Invoke($null,@($drawing,$true)).ToString() -ne 'Hidden'){throw 'Pod off must not depend on wallpaper'}
 $expectedMode=if($drawing){'Masked'}else{'Native'}
 if($mode.Invoke($null,@($drawing,$false)).ToString() -ne $expectedMode){throw 'Pod on mode'}
}
$outline=$vistaPatch.GetMethod('OutlineMask',$f)
foreach($alpha in $true,$false){
 $src=[UnityEngine.Color32[]]::new(16)
 if(!$alpha){for($i=0;$i -lt 16;$i++){$src[$i]=[UnityEngine.Color32]::new(0,0,0,255)}}
 $src[0]=[UnityEngine.Color32]::new(255,255,255,255)
 $mask=$outline.Invoke($null,@($src,4,4))
 if($mask.Length -ne 100 -or !$mask[3].a -or !$mask[30].a -or !$mask[36].a -or $mask[37].a -or $mask[0].a){throw 'Pod border dilation'}
 $spans=[Collections.Generic.List[UnityEngine.Rect]]::new()
 $vistaPatch.GetMethod('Raster',$f).Invoke($null,@($mask,10,10,$spans))
 if(!$spans.Count){throw 'Missing geometry outline'}
}
'Pod scenery modes and outline masks passed'
$oldImage=[Newtonsoft.Json.JsonConvert]::DeserializeObject('{"Enabled":true}',[WorldBackgroundEditor.ImageSettings])
if($oldImage.HideBiomes){throw "Biome migration"}
if($oldImage.BaseRGB -ne 0x433523){throw 'Sand default'}
$native=$wall.Assembly.GetType('WorldBackgroundEditor.BiomeBackdrop')
$back=$native.GetMethod('Transpiler',$f).Invoke($null,$argsSky)
$draws=@($back|Where-Object {$_.operand.Name -eq 'DrawWorld'})
if($draws.Count -ne 1 -or @($back|Where-Object {$_.operand.Name -eq 'DrawStars'}).Count -ne 1){throw 'Native world draw alongside stars'}
$pickerType=$wall.Assembly.GetType('WorldBackgroundEditor.BackgroundPicker')
$types=$pickerType.GetField('zones',$f).GetValue($null)
if($types.Length -ne 8 -or $oldImage.BiomePreset -ne -1){throw 'Native preset migration'}
$oldImage.HideBiomes=$true
foreach($n in 0..7){
 $oldImage.BiomePreset=$n
 $oldImage.Clamp()
 if($oldImage.GetType().GetProperty('Solid',$f).GetValue($oldImage)){throw 'Solid layer covers native biome'}
 $zonesCopy=[ProcGen.SubWorld+ZoneType[]]@('Forest','Space','Sandstone','RocketInterior','Forest')
 $targets=[Collections.Generic.List[int]]::new()
 $origins=[Collections.Generic.Dictionary[ProcGen.SubWorld+ZoneType,byte]]::new()
 $map=[byte[]]::new(15)
 $map[7]=5
 $zonesCopy[2]=$types[$n]
 $native.GetMethod('Scan',$f).Invoke($null,@($map,$zonesCopy,5,1,0,3,1,$targets,$origins))
 if($targets.Count -ne 1 -or $targets[0] -ne 6 -or $origins[$types[$n]] -ne 5 -or $zonesCopy[2] -ne $types[$n]){throw 'Native biome target scan'}
}
$oldImage.BiomePreset=88
$oldImage.Clamp()
if($oldImage.BiomePreset -ne -1){throw 'Invalid preset'}
'Eight biome textures, draw binding and protected regions passed'
$tintSettings=[WorldBackgroundEditor.ImageSettings]::new()
$tintSettings.HideBiomes=$true
$stored=$tintSettings.GetType().GetProperty('StoredColor',$f)
$stored.SetValue($tintSettings,0x123456)
foreach($n in 0..7){
 $tintSettings.BiomePreset=$n
 if($stored.GetValue($tintSettings) -ne -1){throw 'Expected native tint'}
 $stored.SetValue($tintSettings,[int](0x102030+$n))
}
$tintCopy=$tintSettings.GetType().GetMethod('Snapshot',$f).Invoke($tintSettings,$null)
$stored.SetValue($tintSettings,-1)
if($tintCopy.BiomeTints[7] -ne 0x102037){throw 'Tint snapshot aliased'}
$tintReload=[Newtonsoft.Json.JsonConvert]::DeserializeObject([Newtonsoft.Json.JsonConvert]::SerializeObject($tintSettings),[WorldBackgroundEditor.ImageSettings])
$tintReload.Clamp()
if($tintReload.BiomeTints[7] -ne -1 -or $tintReload.BaseRGB -ne 0x123456){throw 'Reset crossed into solid color'}
foreach($n in 0..6){if($tintReload.BiomeTints[$n] -ne (0x102030+$n)){throw 'Tint persistence'}}
$hasBase=$tintReload.GetType().GetProperty('Tinted',$f)
$overlayColor=$tintReload.GetType().GetMethod('BaseColor',$f)
$grade=$wall.Assembly.GetType('WorldBackgroundEditor.BiomeColor').GetMethod('Grade',$f)
$sourcePixels=[UnityEngine.Color32[]]::new(256)
$destPixels=[UnityEngine.Color32[]]::new(256)
foreach($i in 0..255){$sourcePixels[$i]=[UnityEngine.Color32]::new($i,(255-$i),(($i*7)%256),$i)}
foreach($target in 0,0xffffff,0xff0000,0x00ff00,0x0000ff,0x95724d){
 foreach($amount in 0,48,100){
  $grade.Invoke($null,@($sourcePixels,$destPixels,$target,$amount))
  foreach($i in 0..255){
   $a=$sourcePixels[$i];$b=$destPixels[$i]
   $delta=30*($a.r-$b.r)+59*($a.g-$b.g)+11*($a.b-$b.b)
   if([Math]::Abs($delta) -gt 150 -or $a.a -ne $b.a){throw 'Lost luma or alpha'}
   if(!$amount -and ($a.r -ne $b.r -or $a.g -ne $b.g -or $a.b -ne $b.b)){throw 'Zero strength changed RGB'}
  }
 }
}
$edgeIDs=[byte[]]@(255,0,7,3,5,0)
$native.GetMethod('Scan',$f).Invoke($null,@($edgeIDs,[ProcGen.SubWorld+ZoneType[]]@('Forest','Forest'),2,0,0,2,1,$targets,$origins))
if($targets.Count -ne 1 -or $targets[0] -ne 3 -or $origins.Count -ne 1 -or $origins[$types[1]] -ne 5){throw 'Sky texel or stale target'}
$cacheType=$wall.Assembly.GetType('WorldBackgroundEditor.BiomeColor+Slices')
$cache=$cacheType.GetConstructor($f,$null,[type[]]@([int]),$null).Invoke([object[]]@(11))
$matchTint=$cacheType.GetMethod('Matches',$f)
$markTint=$cacheType.GetMethod('Mark',$f)
$cacheType.GetMethod('Store',$f).Invoke($cache,@(5,$sourcePixels))
$markTint.Invoke($cache,@(5,0,48))
$markTint.Invoke($cache,@(7,0xffffff,100))
if(!$matchTint.Invoke($cache,@(5,0,48)) -or $matchTint.Invoke($cache,@(5,0,0)) -or $matchTint.Invoke($cache,@(5,1,48)) -or $matchTint.Invoke($cache,@(4,0,48))){throw 'Tint key mismatch'}
$markTint.Invoke($cache,@(5,0xff0000,48))
if($matchTint.Invoke($cache,@(5,0,48)) -or !$matchTint.Invoke($cache,@(7,0xffffff,100)) -or ![object]::ReferenceEquals($cacheType.GetMethod('Get',$f).Invoke($cache,@(5)),$sourcePixels)){throw 'Shared texture slot'}
$retryType=$wall.Assembly.GetType('WorldBackgroundEditor.RenderRetry')
$retry=[Activator]::CreateInstance($retryType,$true)
$ready=$retryType.GetMethod('Ready',$f)
[float]$now=10
foreach($delay in 1,2,4,8,16,30,30){
 $retryType.GetMethod('Fail',$f).Invoke($retry,@($now))
 $now+=$delay
 if($ready.Invoke($retry,@([float]($now-.1))) -or !$ready.Invoke($retry,@($now))){throw 'Render retry interval'}
}
$retryType.GetMethod('Reset',$f).Invoke($retry,$null)
if(!$ready.Invoke($retry,@([float]0))){throw 'Render retry reset'}
'Cached texture slots, terrain scan and render retries passed'
'4608 luma and alpha samples plus sky edge passed'
$tintReload.Enabled=$false
$tintReload.Opacity=0
if($hasBase.GetValue($tintReload)){throw 'Reset must remove tint'}
foreach($n in 0..7){
 $tintReload.BiomePreset=$n
 $stored.SetValue($tintReload,0xff0000)
 $red=$overlayColor.Invoke($tintReload,$null)
 $stored.SetValue($tintReload,0x0000ff)
 $blue=$overlayColor.Invoke($tintReload,$null)
 if(!$hasBase.GetValue($tintReload) -or $red.r -ne 1 -or $blue.b -ne 1 -or $blue.r -ne 0 -or $blue.a -ne 1){throw 'Live biome tint'}
}
$tintReload.BiomePreset=-1
if($overlayColor.Invoke($tintReload,$null).a -ne 1){throw 'Solid alpha'}
'Independent biome tints, reset and snapshot passed'
$strength=$tintReload.GetType().GetProperty('Strength',$f)
foreach($n in 0..7){
 $tintReload.BiomePreset=$n
 if($strength.GetValue($tintReload) -ne 48){throw 'Initial tint strength'}
 $strength.SetValue($tintReload,[int]($n*15))
 if($hasBase.GetValue($tintReload) -ne ($n -gt 0)){throw 'Zero tint bypass'}
 $a=$strength.GetValue($tintReload)/100.0
 if([math]::Abs($a-[math]::Min(1.0,$n*0.15)) -gt 0.0001){throw 'Tint amount'}
}
$strengthCopy=$tintReload.GetType().GetMethod('Snapshot',$f).Invoke($tintReload,$null)
$strength.SetValue($tintReload,1)
$strengthSaved=[Newtonsoft.Json.JsonConvert]::DeserializeObject([Newtonsoft.Json.JsonConvert]::SerializeObject($strengthCopy),[WorldBackgroundEditor.ImageSettings])
if(($strengthSaved.TintStrengths -join ',') -ne '0,15,30,45,60,75,90,100'){throw 'Per-preset strength persistence'}
'Separate tint strengths passed'
$oldImage.BaseRGB=0x123456
$oldImage.HideBiomes=$true
if($oldImage.CoverPodVista){throw 'Vista migration'}
$oldImage.CoverPodVista=$true
$roundtrip=[Newtonsoft.Json.JsonConvert]::DeserializeObject([Newtonsoft.Json.JsonConvert]::SerializeObject($oldImage),[WorldBackgroundEditor.ImageSettings])
if($roundtrip.BaseRGB -ne 0x123456){throw 'Base color persistence'}
$palette=$wall.Assembly.GetType('WorldBackgroundEditor.ColorPalette')
$decode=$palette.GetMethod('Decode',$f)
$encode=$palette.GetMethod('RGB',$f)
foreach($sample in @(0,0xffffff,0x808080,0x806c50,0x4f5027,0xff0000,0xff00,255,0x00ffff,0xff00ff,0xffff00,0xfefeff)){
 $channels=[object[]]@($sample,[single]0.4,[single]0.7,[single]0)
 $decode.Invoke($null,$channels)
 $result=$encode.Invoke($null,[object[]]@($channels[1],$channels[2],$channels[3]))
 if($result -ne $sample){throw "HSL round trip failed for $sample"}
 if($sample -in 0,0xffffff -and $channels[2] -ne [single]0.7){throw 'Lost saturation at lightness endpoint'}
}
'HSL palette round trips passed'
$setChannel=$roundtrip.GetType().GetMethod('SetChannel',$f)
foreach($case in @(@(16,255,0xff3456),@(8,0,0xff0056),@(0,127,0xff007f))){
 $setChannel.Invoke($roundtrip,@($case[0],$case[1]))
 if($roundtrip.BaseRGB -ne $case[2]){throw 'Live RGB channel update'}
}
$roundtrip.BaseRGB=-1
$roundtrip.Clamp()
if($roundtrip.BaseRGB -ne 0x433523){throw 'Invalid base color'}
if(!$roundtrip.HideBiomes){throw "Biome persistence"}
if(!$roundtrip.CoverPodVista){throw 'Vista setting'}
'Pod vista binding, default and persistence passed'
$podType=$wall.Assembly.GetType('WorldBackgroundEditor.PodVista')
$px=[UnityEngine.Color32[]]::new(8)
foreach($i in 1,2,5){$px[$i]=[UnityEngine.Color32]::new(255,255,255,255)}
$runs=[Collections.Generic.List[UnityEngine.Rect]]::new()
$podType.GetMethod('Raster',$f).Invoke($null,@($px,4,2,$runs))
if($runs.Count -ne 2 -or $runs[0].width -ne .5 -or $runs[1].width -ne .25){throw 'Pod mask alpha'}
$parts=[Collections.Generic.List[UnityEngine.Rect]]::new()
$parts.Add([UnityEngine.Rect]::new(0,0,1,1))
foreach($hole in $runs){$podType.GetMethod('Subtract',$f).Invoke($null,@($parts,$hole))}
$area=0
foreach($p in $parts){
 $area+=$p.width*$p.height
 foreach($hole in $runs){if($p.xMin -lt $hole.xMax -and $p.xMax -gt $hole.xMin -and $p.yMin -lt $hole.yMax -and $p.yMax -gt $hole.yMin){throw 'Wallpaper overlaps pod'}}
}
if($area -ne .625){throw 'Unexpected clipped area'}
'Pod alpha silhouette and uncovered area passed'


foreach($layer in $space,$ground){
 $expected=if($layer -eq $ground){25}else{100}
 $settings=$field.GetValue($layer)
 if($settings.Opacity -ne $expected){throw 'Default opacity'}
 $settings.Opacity=63
 $lt.GetMethod('ResetLayout',$f).Invoke($layer,$null)
 if($settings.Opacity -ne $expected){throw 'Reset opacity'}
}
'Layer defaults and opacity reset passed'
$defaults=$lt.GetMethod('Defaults',$f)
$fresh=$defaults.Invoke($ground,$null)
if(!$fresh.Enabled -or $fresh.File -ne 'sample/Grotto.png' -or $fresh.Map -or $fresh.Zoom -ne 100 -or $fresh.X -ne 0 -or $fresh.Y -ne 0 -or $fresh.Opacity -ne 25 -or $fresh.CoverPodVista){throw 'Underground image defaults'}
if(!$fresh.HideBiomes -or $fresh.BiomePreset -ne 1 -or $types[$fresh.BiomePreset].ToString() -ne 'Forest' -or $fresh.TintStrengths[1] -ne 48 -or $fresh.BiomeTints[1] -ne -1){throw 'Forest preset defaults'}
$skyDefaults=$defaults.Invoke($space,$null)
if($skyDefaults.HideBiomes -or $skyDefaults.BiomePreset -ne -1 -or $skyDefaults.Opacity -ne 100){throw 'Space default changed'}
'Native forest and Bell Ferns defaults passed'
$planet=$wall.GetNestedType('Planet',$f).GetMethod('Transpiler',$f)
$ops=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([ParallaxBackgroundObject].GetMethod('LateUpdate',$f))
$before=@($ops|ForEach-Object { $_.operand })
$argsSky[0]=$ops
$after=$planet.Invoke($null,$argsSky)
$changes=@(for($i=0;$i -lt $ops.Count;$i++){if(![object]::Equals($before[$i],$after[$i].operand)){$i}})
if($changes.Count -ne 1 -or $ops.Count -ne $after.Count){throw 'Planet draw count'}
$i=$changes[0]
if($before[$i].Name -ne 'DrawMesh' -or $after[$i].operand.Name -ne 'DrawPlanet' -or $before[$i].ToString().Replace('DrawMesh','DrawPlanet') -ne $after[$i].operand.ToString()){throw 'Planet draw signature'}
$planetSettings=[Newtonsoft.Json.JsonConvert]::DeserializeObject('{"Enabled":true}',[WorldBackgroundEditor.ImageSettings])
if($planetSettings.CoverPlanet){throw 'Planet migration'}
$planetSettings.CoverPlanet=$true
$roundtrip=[Newtonsoft.Json.JsonConvert]::DeserializeObject([Newtonsoft.Json.JsonConvert]::SerializeObject($planetSettings),[WorldBackgroundEditor.ImageSettings])
if(!$roundtrip.CoverPlanet -or $roundtrip.CoverPodVista){throw 'Planet settings'}
'Planet draw isolation, default and persistence passed'
$orbit=$wall.GetNestedType('OrbitPlanet',$f).GetMethod('Transpiler',$f)
$ops=[HarmonyLib.PatchProcessor]::GetOriginalInstructions([OrbitalObject].GetMethod('RenderEveryTick',$f))
$argsSky[0]=$ops
$after=$orbit.Invoke($null,$argsSky)
$hits=@(for($i=0;$i -lt $after.Count;$i++){if($after[$i].operand.Name -eq 'Visible'){$i}})
if($after.Count -ne $ops.Count+6 -or $hits.Count -ne 2 -or $after[$hits[0]-4].operand.Name -ne 'get_activeSelf' -or $after[$hits[1]+1].operand.Name -ne 'SetActive'){throw 'Orbital visibility hooks'}
'Planet visibility filtered at both native checks'
# Test image transforms without requiring Unity graphics.
$strip=$under.GetMethod('Strip',$f)
$strip.Invoke($null,@([single]0,[single]12,[single]0,[single]8,[byte]255,[byte]255))
$mapMask=$under.GetMethod('MapVertices',$f)
$clipped=$under.GetField('clipped',$f).GetValue($null)
$fixedVerts=$under.GetField('vertices',$f).GetValue($null)
$maskUV=$under.GetField('uv',$f).GetValue($null)
$rand=[Random]::new(25)
for($i=0;$i -lt 100;$i++){
    $r=[UnityEngine.Rect]::new($rand.Next(-10,15),$rand.Next(-10,15),$rand.Next(1,18),$rand.Next(1,18))
    $mapMask.Invoke($null,@($r,$false))
    $width=[Math]::Max(0.0,[Math]::Min(12.0,$r.xMax)-[Math]::Max(0.0,$r.xMin))
    $height=[Math]::Max(0.0,[Math]::Min(8.0,$r.yMax)-[Math]::Max(0.0,$r.yMin))
    if(($clipped[2].x-$clipped[0].x)*($clipped[2].y-$clipped[0].y) -ne $width*$height){throw 'Mask clipping'}
    foreach($u in $maskUV){if($u.x -lt 0 -or $u.x -gt 1.00001 -or $u.y -lt 0 -or $u.y -gt 1.00001){throw 'UV bounds'}}
}
$mapMask.Invoke($null,@([UnityEngine.Rect]::new(0,0,24,16),$true))
if($fixedVerts[2].x -ne 12 -or $maskUV[2].x -ne .5 -or $maskUV[2].y -ne .5){throw 'Lost original mask'}
'100 mask transforms and full image restoration passed'
$solid=[UnityEngine.Color32[]]::new(128)
for($i=0;$i -lt 128;$i++){$solid[$i]=[UnityEngine.Color32]::new(255,255,255,255)}
$podType.GetMethod('Raster',$f).Invoke($null,@($solid,8,16,$runs))
if($runs.Count -ne 1 -or $runs[0].height -ne 1){throw 'Coalescing'}
foreach($layer in $space,$ground){
 $folder.SetValue($layer,$lt.GetProperty('DefaultPath',$f).GetValue($layer))
 $scan.Invoke($layer,$null)
 $list=$files.GetValue($layer)
 $it=$list.GetEnumerator()
 $scan.Invoke($layer,$null)
 if(!$it.MoveNext()){throw 'Folder not cached'}
 $fallback=$lt.GetMethod('Fallback',$f).Invoke($layer,@('deleted.png'))
 $path=$resolve.Invoke($null,@($fallback))
 if(!$wall.GetMethod('ValidHeader',$f).Invoke($null,@($path))){throw 'Missing recovery image'}
}
'Mask coalescing, cached scans and recovery images passed'
# Compare incremental masks and compacted save records with per-cell last-write wins.
$rng=[Random]::new(1300)
$drawList=([Klei.WorldDetailSave]::new()).overworldCells
$gridData=[ProcGen.SubWorld+ZoneType[]]::new(32*24)
$expectBiome=[byte[]]::new(32*24)
for($i=0;$i -lt $gridData.Length;$i++){$gridData[$i]='Space'}
$drawList.Add([WorldBackgroundEditor.BackgroundEdit]::Rectangle('Space',0,0,0,31,23))
$local=[Collections.Generic.List[UnityEngine.Rect]]::new()
$full=[Collections.Generic.List[UnityEngine.Rect]]::new()
$maskArgs=@($gridData,32,0,0,32,24,$local)
$rows.Invoke($null,$maskArgs)
$encode=[WorldBackgroundEditor.BackgroundEdit].GetMethod('Encode',$f)
$priorBytes=$encode.Invoke($null,(,$gridData))
$inv=$under.GetMethod('Invalidate',$f)
$patch=$under.GetMethod('PatchRows',$f)
for($n=0;$n -lt 200;$n++){
 $x=$rng.Next(32);$y=$rng.Next(24)
 $right=$rng.Next($x,32);$top=$rng.Next($y,24)
 $zone=[ProcGen.SubWorld+ZoneType](@('Space','Forest','Sandstone')[$rng.Next(3)])
 $biome=[byte]$rng.Next(3)
 [WorldBackgroundEditor.BackgroundEdit]::Overlay($drawList,[WorldBackgroundEditor.BackgroundEdit]::Rectangle($zone,$biome,$x,$y,$right,$top))
 for($j=$y;$j -le $top;$j++){for($k=$x;$k -le $right;$k++){
  $gridData[$j*32+$k]=$zone;$expectBiome[$j*32+$k]=$biome
 }}
 $inv.Invoke($null,@($y,$top))
 $patch.Invoke($null,$maskArgs)
 $under.GetField('firstRow',$f).SetValue($null,[int]::MaxValue)
 $under.GetField('lastRow',$f).SetValue($null,[int]::MinValue)
 $rows.Invoke($null,@($gridData,32,0,0,32,24,$full))
 if($local.Count -ne $full.Count){throw "Row count $n"}
 for($i=0;$i -lt $local.Count;$i++){if(![object]::Equals($local[$i],$full[$i])){throw "Row geometry $n/$i"}}
}
$latest=$encode.Invoke($null,(,$gridData))
if(![object]::ReferenceEquals($latest,$priorBytes)){throw 'No buffer reuse'}
foreach($i in 0..767){
 $point=[UnityEngine.Vector2]::new(($i%32),[math]::Floor($i/32))
 $actual=$null
 foreach($region in $drawList){if($region.poly.Contains($point)){$actual=$region}}
 if($actual.zoneType -ne $gridData[$i] -or $actual.biomeIdx -ne $expectBiome[$i]){throw "Compaction mismatch $i"}
 $value=if($gridData[$i] -eq 'Space'){255}else{[int]$gridData[$i]}
 if($latest[$i] -ne $value){throw "Sim buffer $i"}
}
"200 incremental edits matched full masks and 768 saved cells ($($drawList.Count) records)"
$drawList.Clear()
foreach($n in 0..99){[WorldBackgroundEditor.BackgroundEdit]::Overlay($drawList,[WorldBackgroundEditor.BackgroundEdit]::Rectangle('Forest',1,$n,0,$n,2))}
if($drawList.Count -ne 1){throw 'Adjacent strips'}
if($wall.GetMethod('CheckHeader',$f).Invoke($null,@($path,256))){throw 'Device size limit'}
$settings=[WorldBackgroundEditor.ImageSettings]::new()
$snapshot=$settings.GetType().GetMethod('Snapshot',$f).Invoke($settings,$null)
$settings.File='test.jpg'
if($snapshot.File -eq $settings.File){throw 'Settings snapshot'}
'100 adjacent edits compacted to one record, GPU limit and save snapshot passed'
foreach($type in $under,$podType){
 if(!$type.GetMethod('Prepare',$f).Invoke($null,$null)){throw 'Optional patch dependencies missing'}
}
foreach($fieldName in 'zoneTextureArrayIndices','colourTex','indexTex'){
 if(![SubworldZoneRenderData].GetField($fieldName,$f)){throw "No local zone texture field $fieldName"}
}
'Native texture and optional patch bindings passed'
$gpu=$wall.Assembly.GetType('WorldBackgroundEditor.GpuMask')
foreach($value in 0,25,100){
 $hidden=$gpu.GetMethod("Tint",$f).Invoke($null,@($value,$true))
 $shown=$gpu.GetMethod("Tint",$f).Invoke($null,@($value,$false))
 if($hidden.a -ne 1 -or $shown.a -ne $value/100.0){throw "Biome alpha"}
 foreach($channel in "r","g","b"){
  if($hidden.$channel -ne 1 -or $shown.$channel -ne 1){throw "Biome tint"}
 }
}
$probe=$gpu.GetMethod('ProbeOK',$f)
$colors=[UnityEngine.Color32[]]::new(64)
$colors[9]=[UnityEngine.Color32]::new(255,0,0,255)
$colors[49]=[UnityEngine.Color32]::new(0,255,0,255)
if(!$probe.Invoke($null,(,$colors))){throw 'Stencil probe expected good'}
foreach($i in 9,49,14,54){
 $wrong=[UnityEngine.Color32[]]$colors.Clone()
 $wrong[$i]=[UnityEngine.Color32]::new(255,255,255,255)
 if($probe.Invoke($null,(,$wrong))){throw "Failed stencil $i accepted"}
}
$fits=$gpu.GetMethod('Fits',$f)
if(!$fits.Invoke($null,@(3840,2160,8192)) -or $fits.Invoke($null,@(5120,2880,8192)) -or $fits.Invoke($null,@(2560,1440,2048))){throw 'GPU budget'}
$opaque=$wall.GetMethod('OpaqueSource',$f)
foreach($file in Get-ChildItem WorldBackgroundEditor/Backgrounds -Recurse -Filter '*.png'){
 if(!$opaque.Invoke($null,@($file.FullName))){throw "Unexpected alpha: $file"}
}
$gpuFill=$gpu.GetMethod('Fill',$f)
$colors=[UnityEngine.Color32[]]::new(20*14)
$region=[Collections.Generic.List[UnityEngine.Rect]]::new()
for($i=0;$i -lt 20;$i++){
 $gridData[$rng.Next($gridData.Length)]='RocketInterior'
 $rows.Invoke($null,@($gridData,32,5,4,20,14,$region))
 $gpuFill.Invoke($null,@($colors,20,5,4,$region))
 for($y=0;$y -lt 14;$y++){for($x=0;$x -lt 20;$x++){
    $expected=$gridData[($y+4)*32+5+$x].ToString() -notin 'Space','RocketInterior'
    if(($colors[$y*20+$x].a -eq 255) -ne $expected){throw 'GPU zone mask wrong'}
 }}
}
$frame=[UnityEngine.Rect]::new(-10,5,80,40)
$area=[UnityEngine.Rect]::new(10,15,80,80)
$overlap=$gpu.GetMethod('Intersect',$f).Invoke($null,@($frame,$area))
$dest=$gpu.GetMethod('Relative',$f).Invoke($null,@($overlap,$frame))
if($dest.x -ne .25 -or $dest.y -ne .25 -or $dest.width -ne .75 -or $dest.height -ne .75){throw 'GPU view transform'}
'GPU probe validation, resolution fallback, 4 sample images, 5600 cell comparisons and viewport passed'
$layout=$wall.Assembly.GetType('WorldBackgroundEditor.NativeOptions')
$footer=$layout.GetField('FooterY',$f).GetRawConstantValue()
$content=$layout.GetField('ContentY',$f).GetRawConstantValue()
$height=$layout.GetField('PanelHeight',$f).GetRawConstantValue()
if($content-196-18 -lt $footer+20+10 -or $footer-20 -lt -$height/2 -or $content+195+23 -gt $height/2){throw 'Settings footer clearance'}
'Options footer clearance passed'
