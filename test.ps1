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
if(!$default.FlattenEnabled -or !$default.EditEnabled -or $default.Mode -ne 'Automatic' -or $default.Basis -ne 'Border' -or $default.Offset -ne 0){throw 'Defaults'}
foreach($mask in 0..3){
    $legacy=@{PaintEnabled=[bool]($mask -band 1);RemoveEnabled=[bool]($mask -band 2)}|ConvertTo-Json
    $prior=[Newtonsoft.Json.JsonConvert]::DeserializeObject($legacy,[WorldBackgroundEditor.HeightOptions])
    if($prior.EditEnabled -ne ($mask -ne 0)){throw 'Migration'}
    $prior.FlattenEnabled=[bool]($mask -band 1)
    $prior.EditEnabled=[bool]($mask -band 2)
    $prior.Offset=-4
    $prior.OnOptionsChanged()
    $snapshot=[WorldBackgroundEditor.HeightOptions].GetField('Current',$f).GetValue($null)
    $json=[Newtonsoft.Json.JsonConvert]::SerializeObject($snapshot)
    if($json -match 'PaintEnabled|RemoveEnabled'){throw 'Legacy keys'}
    $check=[Newtonsoft.Json.JsonConvert]::DeserializeObject($json,[WorldBackgroundEditor.HeightOptions])
    if($check.FlattenEnabled -ne $prior.FlattenEnabled -or $check.EditEnabled -ne $prior.EditEnabled -or $check.Offset -ne -4){throw "mask $mask"}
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
