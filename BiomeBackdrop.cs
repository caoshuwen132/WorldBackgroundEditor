using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Obj=UnityEngine.Object;
using Zone=ProcGen.SubWorld.ZoneType;

namespace WorldBackgroundEditor {
 // Override only the native back-wall draw. The simulation, overlays and
 // other shaders still see the original global zone maps.
 [HarmonyPatch(typeof(TerrainBG),"LateUpdate")]
 internal static class BiomeBackdrop {
    static Texture2D colour,index;
    static SubworldZoneRenderData data;
    static WorldContainer owner;
    static Zone[] cells;
    static int choice=-1,textureId;
    internal static int OriginalRGB(int n){
        if(!data) data=Obj.FindFirstObjectByType<SubworldZoneRenderData>();
        if(!data || data.zoneColours==null) return 0xffffff;
        var c=data.zoneColours[(int)BackgroundPicker.ZoneAt(n)];
        return c.r<<16 | c.g<<8 | c.b;
    }
    static readonly RenderRetry retry=new RenderRetry();
    static MaterialPropertyBlock block;
    static readonly List<Vector4> vectors=new List<Vector4>();

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
        var field=AccessTools.Field(typeof(TerrainBG),"worldPlane");
        var draw=AccessTools.Method(typeof(Graphics),"DrawMesh",new[]{typeof(Mesh),typeof(Vector3),
            typeof(Quaternion),typeof(Material),typeof(int),typeof(Camera),typeof(int),typeof(MaterialPropertyBlock)});
        var code=new List<CodeInstruction>(instructions);
        for(int i=0;i+10<code.Count;i++){
            if(field!=null && draw!=null && code[i].LoadsField(field) && code[i+10].Calls(draw)){
                code[i+10].operand=AccessTools.Method(typeof(BiomeBackdrop),"DrawWorld");
                return code;
            }
        }
        Debug.LogWarning("[WorldBackgroundEditor] Native biome draw not found.");
        return code;
    }
    internal static void Invalidate(){choice=-1;owner=null;retry.Reset();}
    internal static void Clear(){
        BiomeColor.Clear();
        src=map=null;offsets.Clear();offsets.TrimExcess();origins.Clear();
        if(colour) Obj.Destroy(colour);
        if(index) Obj.Destroy(index);
        colour=index=null;data=null;owner=null;cells=null;block=null;
        Invalidate();
    }
    static Texture2D src,map;
    static uint colourRevision,indexRevision;
    static readonly List<int> offsets=new List<int>();
    static readonly Dictionary<Zone,byte> origins=new Dictionary<Zone,byte>();
    internal static void Scan(byte[] ids,Zone[] zones,int stride,int left,int bottom,int width,int height,
        List<int> targets,Dictionary<Zone,byte> first){
        targets.Clear();first.Clear();
        for(int y=bottom;y<bottom+height;y++) for(int x=left;x<left+width;x++){
            int k=y*stride+x,p=k*3;
            var zone=zones[k];
            if(zone==Zone.Space || zone==Zone.RocketInterior || ids[p]==255) continue;
            targets.Add(p);
            if(!first.ContainsKey(zone)) first.Add(zone,ids[p+1]);
        }
    }
    static Texture2D InitMap(Texture2D dst,Texture2D input,byte[] bytes){
        if(!dst || dst.width!=input.width || dst.height!=input.height){
            if(dst) Obj.Destroy(dst);
            dst=new Texture2D(input.width,input.height,TextureFormat.RGB24,false);
        }
        dst.filterMode=input.filterMode;dst.wrapMode=input.wrapMode;dst.anisoLevel=input.anisoLevel;
        dst.LoadRawTextureData(bytes);
        return dst;
    }
    static bool PrepareMaps(int n){
        if(!ClusterManager.Instance) return false;
        var world=ClusterManager.Instance.activeWorld;
        if(!world || world.IsModuleInterior) return false;
        if(!data) data=Obj.FindFirstObjectByType<SubworldZoneRenderData>();
        if(!data || data.worldZoneTypes==null || data.worldZoneTypes.Length!=Grid.CellCount) return false;

        var zone=BackgroundPicker.ZoneAt(n);
        if(data.zoneColours==null) return false;
        var tint=data.zoneColours[(int)zone];
        var o=world.WorldOffset;
        if(owner!=world || cells!=data.worldZoneTypes || !src || !map || !colour || !index ||
            src.updateCount!=colourRevision || map.updateCount!=indexRevision){
            src=(Texture2D)BackgroundEdit.colours.GetValue(data);
            map=(Texture2D)BackgroundEdit.indices.GetValue(data);
            if(!src || !map) return false;
            if(src.format!=TextureFormat.RGB24 || map.format!=TextureFormat.RGB24 ||
                src.width!=Grid.WidthInCells || src.height!=Grid.HeightInCells ||
                map.width!=src.width || map.height!=src.height) throw new InvalidOperationException("Unexpected zone map format");
            var originalIds=map.GetRawTextureData();
            Scan(originalIds,data.worldZoneTypes,src.width,o.x,o.y,world.Width,world.Height,offsets,origins);
            colour=InitMap(colour,src,src.GetRawTextureData());
            index=InitMap(index,map,originalIds);
            colourRevision=src.updateCount;indexRevision=map.updateCount;
            choice=-1;
        }
        if(choice==n) return true;
        var textures=(int[])BackgroundEdit.lookup.GetValue(data);
        if(textures==null) return false;
        byte texture=(byte)textures[(int)zone],biome;
        origins.TryGetValue(zone,out biome);
        // Borrow the private buffers only until Apply. No per-switch cluster copies.
        var rgb=colour.GetRawTextureData<byte>();
        var ids=index.GetRawTextureData<byte>();
        foreach(int p in offsets){
            rgb[p]=tint.r;rgb[p+1]=tint.g;rgb[p+2]=tint.b;
            ids[p]=texture;ids[p+1]=biome;ids[p+2]=(byte)zone;
        }
        colour.Apply(false,false);index.Apply(false,false);
        cells=data.worldZoneTypes;owner=world;choice=n;textureId=texture;
        Debug.Log("[WorldBackgroundEditor] Native biome "+zone+" texture="+texture+" biome="+biome);
        return true;
    }
    static void CopyVectors(MaterialPropertyBlock source,string key){
        vectors.Clear();
        source.GetVectorArray(key,vectors);
        if(vectors.Count>0) block.SetVectorArray(key,vectors);
    }
    static void DrawWorld(Mesh mesh,Vector3 pos,Quaternion rotation,Material material,int layer,
        Camera camera,int submesh,MaterialPropertyBlock source){
        var opt=Wallpaper.Ground.Options;
        var properties=source;
        if(opt!=null && opt.HideBiomes && opt.BiomePreset>=0 && retry.Ready(Time.realtimeSinceStartup)){
            try {
                if(PrepareMaps(opt.BiomePreset)){
                    if(block==null) block=new MaterialPropertyBlock();
                    block.Clear();
                    block.SetVector("_BackWallParameters",source.GetVector("_BackWallParameters"));
                    CopyVectors(source,"_ZoneTextureParallaxData");
                    CopyVectors(source,"_BiomeSizeData");
                    block.SetFloat("_BiomeSizeDataLENGTH",source.GetFloat("_BiomeSizeDataLENGTH"));
                    block.SetTexture("_WorldZoneTex",colour);
                    block.SetTexture("_WorldZoneIndexTex",index);
                    BiomeColor.Bind(material,block,textureId,opt);
                    properties=block;retry.Reset();
                }
            } catch(Exception ex){
                owner=null;retry.Fail(Time.realtimeSinceStartup);
                Debug.LogWarning("[WorldBackgroundEditor] Native biome unavailable: "+ex);
            }
        }
        Graphics.DrawMesh(mesh,pos,rotation,material,layer,camera,submesh,properties);
    }
 }
}
