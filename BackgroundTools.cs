using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Klei;
using Zone=ProcGen.SubWorld.ZoneType;
using Cell=Klei.WorldDetailSave.OverworldCell;
using Polygon=Delaunay.Geo.Polygon;

namespace WorldBackgroundEditor {
 public static class BackgroundEdit {
    static readonly Tag marker=new Tag("CSW.WorldBackgroundEditor.Painted");
    static readonly Tag legacyMarker=new Tag("CSW.FlatSpace.Painted");
    public static Cell Rectangle(Zone zone,byte biome,int x,int y,int right,int top) {
        return new Cell {
            zoneType=zone, biomeIdx=biome, tags=new TagSet(new Tag[]{marker}),
            poly=new Polygon(new List<Vector2>{
                new Vector2(x-.5f,y-.5f),new Vector2(right+.5f,y-.5f),
                new Vector2(right+.5f,top+.5f),new Vector2(x-.5f,top+.5f)})
        };
    }

    static bool Painted(Cell c){
        return c.tags!=null && (c.tags.Contains(marker) || c.tags.Contains(legacyMarker));
    }
    static Cell Region(Cell original,float left,float bottom,float right,float top){
        return Rectangle(original.zoneType,original.biomeIdx,(int)(left+.5f),(int)(bottom+.5f),
            (int)(right-.5f),(int)(top-.5f));
    }
    public static void Overlay(List<Cell> list,Cell patch) {
        // Work backwards: join only while no intervening edit can be reordered.
        var r=patch.poly.bounds;
        bool join=true;
        for(int i=list.Count-1;i>=0;i--){
            var old=list[i];
            if(!Painted(old)){join=false;continue;}
            var b=old.poly.bounds;
            if(b.xMin>=r.xMin && b.xMax<=r.xMax && b.yMin>=r.yMin && b.yMax<=r.yMax){
                list.RemoveAt(i);continue;
            }
            bool sameX=b.xMin==r.xMin && b.xMax==r.xMax;
            bool sameY=b.yMin==r.yMin && b.yMax==r.yMax;
            if(join && old.zoneType==patch.zoneType && old.biomeIdx==patch.biomeIdx &&
                ((sameX && b.yMin<=r.yMax && r.yMin<=b.yMax) ||
                 (sameY && b.xMin<=r.xMax && r.xMin<=b.xMax))){
                patch=Region(patch,Mathf.Min(b.xMin,r.xMin),Mathf.Min(b.yMin,r.yMin),
                    Mathf.Max(b.xMax,r.xMax),Mathf.Max(b.yMax,r.yMax));
                r=patch.poly.bounds;list.RemoveAt(i);continue;
            }
            if(!b.Overlaps(r)) {join=false;continue;}
            join=false;
            // Trim a fully overwritten edge without splitting the older record.
            if(r.yMin<=b.yMin && r.yMax>=b.yMax){
                if(r.xMin<=b.xMin) list[i]=Region(old,r.xMax,b.yMin,b.xMax,b.yMax);
                else if(r.xMax>=b.xMax) list[i]=Region(old,b.xMin,b.yMin,r.xMin,b.yMax);
            } else if(r.xMin<=b.xMin && r.xMax>=b.xMax){
                if(r.yMin<=b.yMin) list[i]=Region(old,b.xMin,r.yMax,b.xMax,b.yMax);
                else if(r.yMax>=b.yMax) list[i]=Region(old,b.xMin,b.yMin,b.xMax,r.yMin);
            }
        }
        list.Add(patch);
    }

    static readonly System.Reflection.MethodInfo send=AccessTools.Method(typeof(SubworldZoneRenderData),"InitSimZones");
    internal static readonly System.Reflection.FieldInfo lookup=AccessTools.Field(typeof(SubworldZoneRenderData),"zoneTextureArrayIndices");
    internal static readonly System.Reflection.FieldInfo colours=AccessTools.Field(typeof(SubworldZoneRenderData),"colourTex");
    internal static readonly System.Reflection.FieldInfo indices=AccessTools.Field(typeof(SubworldZoneRenderData),"indexTex");
    static byte[] buffer;
    static bool nativeRefresh;
    internal static void Clear(){buffer=null;nativeRefresh=false;}
    internal static byte[] Encode(Zone[] zones){
        // The native message requires a full snapshot, including edits by other mods.
        if(buffer==null || buffer.Length!=zones.Length) buffer=new byte[zones.Length];
        for(int i=0;i<zones.Length;i++) buffer[i]=zones[i]==Zone.Space?(byte)255:(byte)zones[i];
        return buffer;
    }
    static bool RefreshRegion(SubworldZoneRenderData data,Zone zone,byte biome,int x,int y,int right,int top){
        if(nativeRefresh || lookup==null || colours==null || indices==null) return false;
        try{
            var colour=colours.GetValue(data) as Texture2D;
            var index=indices.GetValue(data) as Texture2D;
            var ids=lookup.GetValue(data) as int[];
            if(!colour || !index || colour.format!=TextureFormat.RGB24 || index.format!=TextureFormat.RGB24 ||
                colour.width!=Grid.WidthInCells || index.width!=colour.width ||
                colour.height!=Grid.HeightInCells || index.height!=colour.height ||
                !colour.isReadable || !index.isReadable || ids==null) return false;
            var tint=data.zoneColours[(int)zone];
            byte id=zone==Zone.Space?(byte)255:(byte)ids[(int)zone];
            var rgb=colour.GetRawTextureData<byte>();
            var map=index.GetRawTextureData<byte>();
            for(int j=y;j<=top;j++){
                int k=Grid.XYToCell(x,j)*3;
                for(int i=x;i<=right;i++,k+=3){
                    rgb[k]=tint.r;rgb[k+1]=tint.g;rgb[k+2]=tint.b;
                    map[k]=id;map[k+1]=biome;map[k+2]=(byte)zone;
                }
            }
            colour.Apply(false,false);index.Apply(false,false);
            return true;
        }catch(System.Exception ex){
            nativeRefresh=true;
            Debug.LogWarning("[WorldBackgroundEditor] Restoring native zone refresh: "+ex.Message);
            return false;
        }
    }

    internal static void Paint(Zone zone,int x,int y,int right,int top) {
        if(!HeightOptions.Current.EditEnabled) return;
        var world=ClusterManager.Instance.activeWorld;
        if(!world || world.IsModuleInterior) return;
        var origin=world.WorldOffset;
        x=Mathf.Max(x,origin.x); y=Mathf.Max(y,origin.y);
        right=Mathf.Min(right,origin.x+world.Width-1);
        top=Mathf.Min(top,origin.y+world.Height-1);
        if(right<x || top<y) return;
        var data=Object.FindFirstObjectByType<SubworldZoneRenderData>();
        if(!data || data.worldZoneTypes==null) return;
        var zones=data.worldZoneTypes;
        var list=SaveLoader.Instance.clusterDetailSave.overworldCells;
        byte biome=0;
        foreach(var c in list) if(c.zoneType==zone) {biome=c.biomeIdx;break;}

        if(send==null || zones.Length!=Grid.CellCount) return;
        bool changed=false;
        for(int j=y;j<=top;j++) for(int i=x;i<=right;i++) {
            int k=Grid.XYToCell(i,j);
            if(!Grid.IsValidCell(k) || !Grid.IsActiveWorld(k) || zones[k]==Zone.RocketInterior) return;
            if(zones[k]!=zone) changed=true;
        }
        if(!changed) return;
        // Both native rasterizers visit saved polygons in list order, last match wins.
        Overlay(list,Rectangle(zone,biome,x,y,right,top));
        for(int j=y;j<=top;j++) for(int i=x;i<=right;i++) zones[Grid.XYToCell(i,j)]=zone;
        Underground.Invalidate(y,top);
        send.Invoke(data,new object[]{Encode(zones)});
        if(!RefreshRegion(data,zone,biome,x,y,right,top)) data.OnActiveWorldChanged();
    }
 }

 public sealed class BackgroundTool : DragTool {
    Zone selected;
    static BackgroundTool instance;
    internal static void Begin(Zone zone) {
        if(!HeightOptions.Current.EditEnabled) return;
        var player=PlayerController.Instance;
        if(!player || !DigTool.Instance) return;
        if(!instance) {
            var go=new GameObject("WorldBackgroundEditorBrush");
            go.SetActive(false);
            go.transform.SetParent(player.transform,false);
            instance=go.AddComponent<BackgroundTool>();
            foreach(string name in new[]{"areaVisualizer","areaVisualizerTextPrefab","boxCursor","areaColour","cursor","cursorOffset","viewMode","visualizerLayer"}) {
                var field=AccessTools.Field(typeof(DragTool),name);
                field.SetValue(instance,field.GetValue(DigTool.Instance));
            }
            AccessTools.Field(typeof(DragTool),"mode").SetValue(instance,Mode.Box);
            go.SetActive(true);
            go.SetActive(false);
        }
        instance.selected=zone;
        // Match PlanScreen.OnSelectBuilding while activating a non-BuildTool.
        var plan=PlanScreen.Instance;
        var info=plan.ProductInfoScreen;
        var depth=AccessTools.Field(typeof(PlanScreen),"ignoreToolChangeMessages");
        var configuring=AccessTools.Field(typeof(ProductInfoScreen),"configuring");
        int old=(int)depth.GetValue(plan);
        bool wasConfiguring=(bool)configuring.GetValue(info);
        try {
            depth.SetValue(plan,old+1);
            configuring.SetValue(info,true);
            player.ActivateTool(instance);
            instance.TintPreview();
        } finally {
            configuring.SetValue(info,wasConfiguring);
            depth.SetValue(plan,old);
        }
    }
    bool drawing;
    void TintPreview() {
        if(areaVisualizerSpriteRenderer)
            areaVisualizerSpriteRenderer.material.color=selected==Zone.Space
                ? new Color(1f,.28f,.32f,.55f) : new Color(.72f,.90f,1f,.5f);
    }
    void Preview(Vector3 cursorPos) {
        var sprite=areaVisualizerSpriteRenderer;
        if(!sprite || drawing) return;
        var xy=Grid.PosToXY(cursorPos);
        int cell=Grid.PosToCell(cursorPos);
        var world=ClusterManager.Instance.activeWorld;
        bool valid=hasFocus && world && !world.IsModuleInterior && xy.x>=0 && xy.x<Grid.WidthInCells
            && xy.y>=0 && xy.y<Grid.HeightInCells && Grid.IsValidCell(cell) && Grid.IsActiveWorld(cell);
        if(sprite.gameObject.activeSelf!=valid) sprite.gameObject.SetActive(valid);
        if(!valid) return;
        sprite.size=Vector2.one;
        sprite.transform.position=new Vector3(xy.x+.5f,xy.y+.5f,0f);
    }
    public override void OnFocus(bool focus) {
        bool regained=focus && !hasFocus;
        base.OnFocus(focus);
        if(regained && !drawing) Preview(PlayerController.GetCursorPos(KInputManager.GetMousePos()));
        if(!focus && !drawing && areaVisualizerSpriteRenderer)
            areaVisualizerSpriteRenderer.gameObject.SetActive(false);
    }
    public override void OnMouseMove(Vector3 pos) {
        base.OnMouseMove(pos);
        Preview(pos);
    }
    public override void OnLeftClickDown(Vector3 pos) {
        drawing=true;
        base.OnLeftClickDown(pos);
        if(areaVisualizerSpriteRenderer) {
            var xy=Grid.PosToXY(pos);
            areaVisualizerSpriteRenderer.size=Vector2.one;
            areaVisualizerSpriteRenderer.transform.position=new Vector3(xy.x+.5f,xy.y+.5f,0f);
        }
    }
    public override void OnLeftClickUp(Vector3 pos) {
        base.OnLeftClickUp(pos);
        drawing=false;
        Preview(pos);
    }
    protected override void OnDeactivateTool(InterfaceTool next) {
        drawing=false;
        if(areaVisualizerSpriteRenderer) areaVisualizerSpriteRenderer.gameObject.SetActive(false);
        base.OnDeactivateTool(next);
    }
    // Leave right mouse input to PlayerController.UpdateDrag and PlanScreen.OnKeyUp.
    // Consuming mouse-down here would cancel the tool before the pan threshold.
    public override bool ShowHoverUI() {return false;}
    protected override void OnDragTool(int cell,int distance) {}
    protected override void OnDragComplete(Vector3 start,Vector3 end) {
        var a=Grid.PosToXY(start); var b=Grid.PosToXY(end);
        BackgroundEdit.Paint(selected,Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
    }
 }

 [HarmonyPatch(typeof(PlanScreen),"CreateButton")]
 static class BackgroundMenu {
    static readonly List<GameObject> buttons=new List<GameObject>();
    static string T(string zh,string en) {return NativeOptions.T(zh,en);}
    internal static bool IsBase(object category,bool searchEmpty,bool enabled) {
        return enabled && searchEmpty && category is HashedString && (HashedString)category==new HashedString("Base");
    }
    static Transform anchor;
    static bool glassFound;
    internal static bool UseAnchor(string id,bool hasGlass) {
        return id==GlassExteriorWallConfig.ID || (!hasGlass && id==ExteriorWallConfig.ID);
    }
    internal static void Reorder() {
        if(!anchor || buttons.Count!=2 || !buttons[0] || !buttons[1]) return;
        var build=buttons[0].transform;
        var remove=buttons[1].transform;
        if(build.GetSiblingIndex()==anchor.GetSiblingIndex()+1 &&
           remove.GetSiblingIndex()==anchor.GetSiblingIndex()+2) return;
        // The game moves its own buttons to the end when sorting search results.
        build.SetAsLastSibling();
        remove.SetAsLastSibling();
        int first=anchor.GetSiblingIndex()+1;
        build.SetSiblingIndex(first);
        remove.SetSiblingIndex(first+1);
    }
    static bool Visible(PlanScreen plan) {
        var active=plan.ActiveCategoryToggleInfo;
        return active!=null && IsBase(active.userData,BuildingGroupScreen.SearchIsEmpty,HeightOptions.Current.EditEnabled);
    }
    internal static void Refresh(PlanScreen plan) {
        if(buttons.Count==0) return;
        bool show=Visible(plan);
        if(show) Reorder();
        foreach(var go in buttons) if(go && go.activeSelf!=show) go.SetActive(show);
    }
    static void Postfix(PlanScreen __instance,BuildingDef def,GameObject parent,HashedString plan_category,GameObject __result) {
        if(!def || !UseAnchor(def.PrefabID,glassFound) || plan_category!=new HashedString("Base") || !parent || !__result) return;
        Clear();
        // Use drywall only if this menu lacks the glass background wall.
        var active=__instance.ActiveCategoryToggleInfo;
        if(active==null || !IsBase(active.userData,true,HeightOptions.Current.EditEnabled)) return;
        var sample=__result.GetComponentInChildren<LocText>(true);
        if(!sample) sample=PlanScreen.Instance.GetComponentInChildren<LocText>(true);
        if(!sample) return;
        anchor=__result.transform;
        glassFound=def.PrefabID==GlassExteriorWallConfig.ID;
        for(int n=0;n<2;n++) {
            bool remove=n==1;

            var box=NativeOptions.Box(parent.transform,remove?"WorldBackgroundEditorRemove":"WorldBackgroundEditorBuild",0,0,90,108,remove?"#54354A":"#28545A");
            buttons.Add(box.gameObject);
            box.gameObject.SetActive(Visible(__instance));
            var layout=box.GetComponent<LayoutElement>();
            layout.ignoreLayout=false;
            layout.preferredHeight=100;
            box.SetSiblingIndex(anchor.GetSiblingIndex()+buttons.Count);
            var button=box.gameObject.AddComponent<Button>();
            button.targetGraphic=box.GetComponent<Image>();
            NativeOptions.Label(box,sample,remove?"-":"+",0,15,80,36);
            var label=NativeOptions.Label(box,sample,remove?T("拆除背景","To space"):T("建造背景","Paint"),0,-22,85,15);
            label.enableAutoSizing=true; label.fontSizeMin=10;label.fontSizeMax=15;
            button.onClick.AddListener(delegate {
                if(Visible(__instance)) BackgroundPicker.Open(remove);
            });
        }
    }
    internal static void Clear() {
        foreach(var go in buttons) if(go) {go.SetActive(false); Object.Destroy(go);}
        buttons.Clear();
        anchor=null;
        glassFound=false;
    }
 }
 [HarmonyPatch(typeof(PlanScreen),"SortButtons")]
 static class BackgroundOrder {
    static void Postfix(){BackgroundMenu.Reorder();}
 }
 [HarmonyPatch(typeof(PlanScreen),"UpdateBuildingButtonList")]
 static class BackgroundCategoryFilter {
    static void Prefix(PlanScreen __instance){BackgroundMenu.Refresh(__instance);}
 }
 [HarmonyPatch(typeof(PlanScreen),"ClearButtons")]
 static class MenuCleanup { static void Prefix(){BackgroundMenu.Clear();} }
}

