using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Klei;
using UnityEngine;
using Delaunay.Geo;
using Cell = Klei.WorldDetailSave.OverworldCell;
using Zone = ProcGen.SubWorld.ZoneType;

namespace WorldBackgroundEditor {
 public sealed class Mod : KMod.UserMod2 {
    public override void OnLoad(Harmony harmony) {
        base.OnLoad(harmony);
        Wallpaper.Root=mod.ContentPath;
        NativeOptions.Load(mod.ContentPath);
    }
 }
 public enum HeightMode { Automatic, Fixed }
 public enum AutoBase { Border, Area }
 public sealed class HeightOptions {
    internal static volatile HeightOptions Current = new HeightOptions();
    public HeightMode Mode { get; set; }
    public AutoBase Basis { get; set; }
    public int Offset { get; set; }
    public int FixedHeight { get; set; }
    public bool WallpaperPanelEnabled { get; set; }
    public bool FlattenEnabled { get; set; }
    private bool? edit,legacyPaint,legacyRemove;
    [Newtonsoft.Json.JsonProperty("PaintEnabled")]
    private bool LegacyPaint { set {legacyPaint=value;} }
    [Newtonsoft.Json.JsonProperty("RemoveEnabled")]
    private bool LegacyRemove { set {legacyRemove=value;} }
    public bool EditEnabled {
        get { return edit ?? (legacyPaint!=false || legacyRemove!=false); }
        set { edit=value; }
    }
    public HeightOptions() {
        FixedHeight=20;
        FlattenEnabled=true;
        WallpaperPanelEnabled=true;
        Mode=HeightMode.Automatic;
        Basis=AutoBase.Border;
        Offset=0;
    }
    internal HeightOptions Copy() { return (HeightOptions)MemberwiseClone(); }

    // Older settings used Height=0 for border alignment.
    [Newtonsoft.Json.JsonProperty("Height")]
    private int LegacyHeight {
        set { if(value>0) { Mode=HeightMode.Fixed; FixedHeight=value; } }
    }
    public void OnOptionsChanged() {
        var copy=Copy();
        copy.Offset=Math.Max(-1024,Math.Min(1024,Offset));
        copy.FixedHeight=Math.Max(1,Math.Min(1024,FixedHeight));
        Current=copy;
    }
    [Newtonsoft.Json.JsonIgnore] public bool UsesBorder {
        get { return Mode!=HeightMode.Fixed && Basis!=AutoBase.Area; }
    }
    public int FirstSpaceRow(int bottom,int top,int border,int areaRow) {
        int baseline=UsesBorder && border>bottom && border<top ? border : areaRow;
        int target=Mode==HeightMode.Fixed ? top-FixedHeight : baseline-Offset;
        return Math.Max(bottom+1,Math.Min(top-1,target));
    }
 }
 [HarmonyPatch(typeof(ProcGenGame.WorldGenSimUtil), "SaveSim")]
 public static class Boundary {
    // At this point the per-world list is complete and still uses local coordinates.
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
        bool found = false;
        foreach (var op in instructions) {
            yield return op;
            if (op.StoresField(AccessTools.Field(typeof(WorldDetailSave),"globalWorldSeed"))) {
                found = true;
                yield return new CodeInstruction(OpCodes.Ldloc_0);
                yield return new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(typeof(SimSaveFileStructure),"worldDetail"));
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Boundary),"Apply"));
            }
        }
        if (!found) throw new InvalidOperationException("WorldBackgroundEditor: incompatible SaveSim");
    }

    public static List<Vector2> Clip(List<Vector2> points, float h) {
        var result = new List<Vector2>();
        var a = points[points.Count-1];
        foreach (var b in points) {
            if ((a.y<h && b.y>h) || (a.y>h && b.y<h))
                result.Add(new Vector2(a.x+(b.x-a.x)*((h-a.y)/(b.y-a.y)),h));
            if (b.y<=h) result.Add(b);
            a=b;
        }
        return result;
    }

    // SaveSim runs after settling, while the per-world simulation grid is live.
    public static void Apply(WorldDetailSave save) {
        var options=HeightOptions.Current;
        if(!options.FlattenEnabled) return;
        int row=0;
        if(options.UsesBorder && Grid.WidthInCells>1 && Grid.HeightInCells>1) {
            var neutronium=ElementLoader.FindElementByHash(SimHashes.Unobtanium);
            if(neutronium!=null)
                row=BorderRow(Grid.WidthInCells,Grid.HeightInCells,
                    i=>Grid.ElementIdx[i]==neutronium.idx);
        }
        Flatten(save,options,row);
    }

    public static int BorderRow(int width,int rows,Func<int,bool> isBorder) {
        int best=0;
        foreach(int x in new int[]{0,width-1}) {
            // Ignore isolated cells and a possible separate ceiling.
            int run=0,longest=0,end=0;
            for(int y=0;y<rows;y++) {
                run=isBorder(y*width+x) ? run+1 : 0;
                if(run>longest) { longest=run; end=y+1; }
            }
            if(longest>=2 && end<rows) best=Math.Max(best,end);
        }
        return best;
    }

    public static void Flatten(WorldDetailSave save,HeightOptions options,int row) {
        if(!options.FlattenEnabled) return;
        var cells=save.overworldCells;
        var land=new List<Cell>();
        Cell sky=null;
        float left=float.MaxValue,right=float.MinValue,top=float.MinValue,bottom=float.MaxValue;
        double area=0;
        foreach(var c in cells) {
            if(c.zoneType==Zone.RocketInterior) return;
            var r=c.poly.bounds;
            left=Math.Min(left,r.xMin); right=Math.Max(right,r.xMax);
            top=Math.Max(top,r.yMax); bottom=Math.Min(bottom,r.yMin);
            if(c.zoneType==Zone.Space) {
                sky=c;
                area+=Math.Abs(c.poly.Area());
            } else land.Add(c);
        }
        if(sky==null || land.Count==0 || right<=left) return;
        // The game samples integer coordinates. Keep the seam between samples.

        float h=options.FirstSpaceRow((int)Math.Ceiling(bottom),(int)Math.Ceiling(top),
            row,(int)Math.Round(top-area/(right-left)))-0.5f;
        if(h<=bottom || h>=top) return;
        var output=new List<Cell>();
        foreach(var c in cells) {
            if(c.poly.bounds.yMin>=h) continue;
            var p=c.poly;
            if(p.bounds.yMax>h) {
                var v=Clip(p.Vertices,h);
                if(v.Count<3) continue;
                p=new Polygon(v);
            }
            var source=c;
            if(c.zoneType==Zone.Space) {
                float best=float.MaxValue;
                foreach(var l in land) {
                    if(l.poly.bounds.yMin>=h) continue;
                    float d=(l.poly.bounds.center-p.bounds.center).sqrMagnitude;
                    if(d<best) {best=d; source=l;}
                }
                if(source==c) return;
            }
            output.Add(Copy(source,p));
        }
        if(output.Count==0) return;
        output.Add(Copy(sky,new Polygon(new List<Vector2>{
            new Vector2(left,h),new Vector2(right,h),new Vector2(right,top),new Vector2(left,top)})));
        save.overworldCells=output;
    }

    static Cell Copy(Cell c,Polygon p) {
        return new Cell {poly=p,zoneType=c.zoneType,biomeIdx=c.biomeIdx,tags=c.tags};
    }
 }
}
