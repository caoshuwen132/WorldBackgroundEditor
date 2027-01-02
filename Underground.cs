using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Zone=ProcGen.SubWorld.ZoneType;
using Obj=UnityEngine.Object;

namespace WorldBackgroundEditor {
 [HarmonyPatch(typeof(TerrainBG),"LateUpdate")]
 internal static class Underground {
    static SubworldZoneRenderData data;
    static Zone[] cells;
    static WorldContainer owner;
    internal const int Queue=2502;
    static Mesh mesh,baseMesh;
    static Material material,baseMaterial;
    static Rect placement;
    static bool geometryStale=true;
    static bool fullMesh,maskDirty,vistaFailed;
    static readonly List<Rect> terrain=new List<Rect>();
    static readonly List<Rect> changedRows=new List<Rect>();
    static int firstRow=int.MaxValue,lastRow=int.MinValue;
    static Texture2D boundImage;
    static int opacity=-1;
    static readonly List<Vector3> clipped=new List<Vector3>();
    static readonly List<Color32> clippedColors=new List<Color32>();
    static readonly List<Rect> spans=new List<Rect>();
    static readonly List<Vector3> vertices=new List<Vector3>();
    static readonly List<Vector2> uv=new List<Vector2>();
    static readonly List<Color32> colors=new List<Color32>();
    static readonly List<int> indices=new List<int>();

    internal static void Clear() {
        BiomeBackdrop.Clear();
        vistaFailed=false;
        GpuMask.Clear();geometryStale=true;
        BackgroundEdit.Clear();
        PodVista.Clear();
        boundImage=null;opacity=-1;
        firstRow=int.MaxValue;lastRow=int.MinValue;changedRows.Clear();
        if(mesh) Obj.Destroy(mesh);
        if(baseMesh) Obj.Destroy(baseMesh);
        baseMesh=null;
        if(material) Obj.Destroy(material);
        if(baseMaterial) Obj.Destroy(baseMaterial);
        baseMaterial=null;
        mesh=null;material=null;owner=null;data=null;cells=null;
        clipped.Clear();clippedColors.Clear();
        terrain.Clear();spans.Clear();vertices.Clear();uv.Clear();colors.Clear();indices.Clear();
    }
    internal static void Invalidate(int bottom,int top){
        BiomeBackdrop.Invalidate();
        // The row just below the edit may gain or lose the space-edge fade.
        firstRow=Math.Min(firstRow,bottom-1);lastRow=Math.Max(lastRow,top);
    }
    static bool Land(Zone z){return z!=Zone.Space && z!=Zone.RocketInterior;}
    // Only shade the underground side of a ceiling open to space.
    internal static bool Exposed(Zone[] zones,int stride,int x,int y,int limit){
        return y+1<limit && zones[(y+1)*stride+x]==Zone.Space;
    }
    internal static void Rows(Zone[] zones,int stride,int left,int bottom,int width,int height,List<Rect> result){
        result.Clear();
        ScanRows(zones,stride,left,bottom,width,bottom+height,bottom+height,result);
    }
    static int LowerRow(List<Rect> list,int y){
        int lo=0,hi=list.Count;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(list[mid].y<y) lo=mid+1;else hi=mid;
        }
        return lo;
    }
    internal static void PatchRows(Zone[] zones,int stride,int left,int bottom,int width,int height,List<Rect> result){
        int from=Math.Max(bottom,firstRow),end=Math.Min(bottom+height,lastRow+1);
        if(from>=end) return;
        changedRows.Clear();
        ScanRows(zones,stride,left,from,width,end,bottom+height,changedRows);
        int start=LowerRow(result,from);
        result.RemoveRange(start,LowerRow(result,end)-start);
        result.InsertRange(start,changedRows);
    }
    static void ScanRows(Zone[] zones,int stride,int left,int bottom,int width,int end,int limit,List<Rect> result){
        for(int y=bottom;y<end;y++){
            int start=-1;
            bool edge=false;
            for(int x=left;x<=left+width;x++){
                bool land=x<left+width && Land(zones[y*stride+x]);
                bool next=land && Exposed(zones,stride,x,y,limit);
                if(start>=0 && (!land || edge!=next)){
                    result.Add(new Rect(start,y,x-start,1));
                    start=-1;
                }
                if(land && start<0){start=x;edge=next;}
            }
        }
    }
    internal const float FadeDepth=.65f;
    internal static byte Shade(float depth){
        float t=Math.Max(0f,Math.Min(1f,depth/FadeDepth));
        return (byte)(155+100*t*(2-t)+.5f);
    }
    static void Corner(float x,float y,byte light){
        vertices.Add(new Vector3(x,y,0));
        colors.Add(new Color32(light,light,light,255));
        uv.Add(Vector2.zero);
    }
    static readonly List<Rect> parts=new List<Rect>();
    static void ClipSpans(){
        int count=spans.Count;
        for(int i=count-1;i>=0;i--){
            parts.Clear();parts.Add(spans[i]);
            PodVista.Clip(parts);
            if(parts.Count==1 && parts[0]==spans[i]) continue;
            spans[i]=spans[spans.Count-1];spans.RemoveAt(spans.Count-1);
            spans.AddRange(parts);
        }
    }
    static void Strip(float x,float right,float y,float top,byte lo,byte hi){
        int n=vertices.Count;
        Corner(x,y,lo);Corner(x,top,hi);Corner(right,top,hi);Corner(right,y,lo);
        indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        indices.Add(n);indices.Add(n+2);indices.Add(n+3);
    }
    internal static bool Covers(Rect outer,Rect inner){
        return outer.xMin<=inner.xMin && outer.yMin<=inner.yMin && outer.xMax>=inner.xMax && outer.yMax>=inner.yMax;
    }
    // The world-space layer mask owns the topology. Moving an image never
    // re-rasterizes cells or changes the index buffer. Collapse out-of-image
    // quads to zero area when the image does not fill its reference frame.
    static void MapVertices(Rect r,bool full){
        float sx=1f/r.width,sy=1f/r.height;
        if(!full){clipped.Clear();clippedColors.Clear();}
        for(int i=0;i<vertices.Count;i++){
            var v=vertices[i];
            if(!full){
                v.x=Mathf.Clamp(v.x,r.xMin,r.xMax);
                v.y=Mathf.Clamp(v.y,r.yMin,r.yMax);
                clipped.Add(v);
                int n=i&~3;
                var color=colors[i];
                if(colors[n].r!=colors[n+1].r){
                    float t=Mathf.InverseLerp(vertices[n].y,vertices[n+1].y,v.y);
                    color=Color32.Lerp(colors[n],colors[n+1],t);
                }
                clippedColors.Add(color);
            }
            uv[i]=new Vector2((v.x-r.x)*sx,(v.y-r.y)*sy);
        }
    }
    static void Remap(Rect r,bool full,bool fresh){
        MapVertices(r,full);
        if(fresh || !full || !fullMesh){
            mesh.SetVertices(full?vertices:clipped);
            mesh.SetColors(full?colors:clippedColors);
        }
        mesh.SetUVs(0,uv);
        if(fresh) mesh.SetTriangles(indices,0);
        fullMesh=full;
        placement=r;
    }
    static void BuildMask(){
        vertices.Clear();uv.Clear();colors.Clear();indices.Clear();
        int limit=owner.WorldOffset.y+owner.Height;
        foreach(var row in spans){
            float x=row.xMin,right=row.xMax,y=row.yMin,top=row.yMax;

            float edge=(int)row.y+1;
            if(!Exposed(cells,Grid.WidthInCells,(int)row.x,(int)row.y,limit)){
                Strip(x,right,y,top,255,255);
                continue;
            }
            // Measure from the true cell edge, even if the viewport clips the strip.
            for(int i=4;i>=0 && y<top;i--){
                float end=Math.Min(top,edge-i*(FadeDepth/4));
                if(end<=y) continue;
                Strip(x,right,y,end,Shade(edge-y),Shade(edge-end));
                y=end;
            }
        }
        mesh.Clear();
        if(vertices.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;

    }
    static bool Prepare(){
        var field=AccessTools.Field(typeof(TerrainBG),"layer");
        return field!=null && field.FieldType==typeof(int) && AccessTools.Method(typeof(TerrainBG),"LateUpdate")!=null;
    }
    internal static bool HasPicture(ImageSettings opt,bool loaded){
        return opt.Enabled && loaded && opt.Opacity>0;
    }
    static void Postfix(TerrainBG __instance,int ___layer){
        var layer=Wallpaper.Ground;
        bool visible=(layer.Options.Solid || HasPicture(layer.Options,layer.Image)) && __instance.doDraw;
        if(!vistaFailed){
            try {if(PodVista.Update(visible,layer.Options.CoverPodVista)) maskDirty=true;}
            catch(Exception ex){
                vistaFailed=true;maskDirty=true;PodVista.Clear();
                Debug.LogWarning("[WorldBackgroundEditor] Pod mask unavailable: "+ex.Message);
            }
        }
        if(!visible){GpuMask.Suspend();return;}
        try {Draw(layer,___layer);}
        catch(Exception ex){PodVista.Clear();cells=null;layer.Options.Enabled=false;layer.Options.HideBiomes=false;layer.Fail(ex);}
    }
    static void Draw(Wallpaper.Layer layer,int drawLayer){
        if(!ClusterManager.Instance || !CameraController.Instance) return;
        var world=ClusterManager.Instance.activeWorld;
        var cam=CameraController.Instance.baseCamera;
        if(!world || world.IsModuleInterior || !cam || !cam.enabled) return;
        if(!data) data=Obj.FindFirstObjectByType<SubworldZoneRenderData>();
        if(!data || data.worldZoneTypes==null || data.worldZoneTypes.Length!=Grid.CellCount) return;
        var o=world.WorldOffset;
        if(owner!=world || cells!=data.worldZoneTypes){
            Rows(data.worldZoneTypes,Grid.WidthInCells,o.x,o.y,world.Width,world.Height,terrain);
            owner=world;cells=data.worldZoneTypes;maskDirty=true;
        } else if(firstRow<=lastRow){
            PatchRows(cells,Grid.WidthInCells,o.x,o.y,world.Width,world.Height,terrain);
            maskDirty=true;
        }
        firstRow=int.MaxValue;lastRow=int.MinValue;
        var p=cam.transform.position;
        float h=cam.orthographicSize,w=h*cam.aspect;
        var view=new Rect(p.x-w,p.y-h,2*w,2*h);
        var frame=layer.Options.Map?new Rect(o.x,o.y,world.Width,world.Height):view;
        var worldRect=new Rect(o.x,o.y,world.Width,world.Height);
        var image=HasPicture(layer.Options,layer.Image)?layer.Image:null;
        var r=image?layer.Options.Placement(frame,image.width,image.height):worldRect;
        if(GpuMask.TryDraw(layer,image,cam,drawLayer,worldRect,view,r,terrain,cells,maskDirty)){
            maskDirty=false;geometryStale=true;return;
        }
        bool dirty=maskDirty || !mesh || geometryStale;
        if(dirty){
            spans.Clear();spans.AddRange(terrain);
            ClipSpans();
        }
        if(!mesh){mesh=new Mesh();mesh.name="Underground wallpaper";mesh.MarkDynamic();}
        if(!material){
            var shader=Shader.Find("Sprites/Default");
            if(!shader) throw new InvalidOperationException("Missing sprite shader");
            material=new Material(shader);
            material.renderQueue=Queue;
            boundImage=null;opacity=-1;
        }
        bool full=Covers(r,frame);
        if(dirty){
            if(baseMesh){Obj.Destroy(baseMesh);baseMesh=null;}
            BuildMask();maskDirty=false;geometryStale=false;}
        if(dirty || placement!=r || full!=fullMesh) Remap(r,full,dirty);
        if(mesh.vertexCount==0) return;
        if(boundImage!=image){boundImage=image;material.mainTexture=boundImage;}
        if(opacity!=layer.Options.Opacity){
            opacity=layer.Options.Opacity;material.color=new Color(1,1,1,opacity*.01f);
        }
        float z=Grid.GetLayerZ(Grid.SceneLayer.Background)-.001f;
        var pos=new Vector3(0,0,z);
        // Only a cropped image needs a separate, unclipped underground mesh.
        bool backing=layer.Options.Solid && (!image || !full || !layer.Opaque || opacity<100);
        int queue=backing?Queue+1:Queue;
        if(material.renderQueue!=queue) material.renderQueue=queue;
        if(backing){
            if(!baseMaterial){
                baseMaterial=new Material(material.shader);
                baseMaterial.mainTexture=Texture2D.whiteTexture;
                baseMaterial.renderQueue=Queue;
            }
            baseMaterial.color=layer.Options.BaseColor();
            if(!full && !baseMesh){
                baseMesh=new Mesh();
                baseMesh.indexFormat=mesh.indexFormat;
                baseMesh.SetVertices(vertices);
                baseMesh.SetColors(colors);
                baseMesh.SetUVs(0,uv);
                baseMesh.SetTriangles(indices,0);
            }
            Graphics.DrawMesh(full?mesh:baseMesh,pos,Quaternion.identity,baseMaterial,drawLayer);
        }
        if(image) Graphics.DrawMesh(mesh,pos,Quaternion.identity,material,drawLayer);
    }
 }
}
