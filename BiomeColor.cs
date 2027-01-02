using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using Obj=UnityEngine.Object;

namespace WorldBackgroundEditor {
 internal sealed class RenderRetry {
    float next,delay=1;
    internal bool Ready(float now){return now>=next;}
    internal void Fail(float now){next=now+delay;delay=Math.Min(30f,delay*2);}
    internal void Reset(){next=0;delay=1;}
 }
 internal static class BiomeColor {
    static Texture2DArray source;
    static Texture2D upload;
    static RenderTexture output;
    static Color32[] result;
    static readonly Color32[] table=new Color32[256];
    static readonly RenderRetry retry=new RenderRetry();
    static uint revision;
    // Cache original pixels by actual slice, not by biome. A shared slice may
    // need different tints, so remember what was uploaded to each GPU slot.
    internal sealed class Slices {
        readonly Color32[][] pixels;
        readonly int[] keys;
        int count;
        internal Slices(int depth){pixels=new Color32[depth][];keys=new int[depth];}
        internal Color32[] Get(int id){return pixels[id];}
        internal void Store(int id,Color32[] value){
            if(count+value.Length>2097152){Array.Clear(pixels,0,pixels.Length);count=0;}
            pixels[id]=value;count+=value.Length;
        }
        internal bool Matches(int id,int rgb,int strength){return keys[id]==(rgb | (strength+1)<<24);}
        internal void Mark(int id,int rgb,int strength){keys[id]=rgb | (strength+1)<<24;}
    }
    static Slices slices;

    // SetLum with gamut clipping: shrink chroma toward the target luminance
    // until all channels fit, instead of clipping individual highlights.
    static int Light(int r,int g,int b){return (30*r+59*g+11*b+50)/100;}
    internal static Color32 Dye(int rgb,int light){
        int r=rgb>>16,g=(rgb>>8)&255,b=rgb&255;
        double y=(30*r+59*g+11*b)/100.0;
        double low=y-Math.Min(r,Math.Min(g,b)),high=Math.Max(r,Math.Max(g,b))-y;
        double amount=1;
        if(low>light) amount=light/low;
        if(high>255-light) amount=Math.Min(amount,(255-light)/high);
        return new Color32((byte)(light+(r-y)*amount+.5),(byte)(light+(g-y)*amount+.5),
            (byte)(light+(b-y)*amount+.5),255);
    }
    internal static void Grade(Color32[] input,Color32[] dest,int rgb,int strength){
        for(int i=0;i<256;i++) table[i]=Dye(rgb,i);
        int keep=100-strength;
        for(int i=0;i<input.Length;i++){
            var p=input[i];
            var d=table[Light(p.r,p.g,p.b)];
            dest[i]=new Color32((byte)((keep*p.r+strength*d.r+50)/100),
                (byte)((keep*p.g+strength*d.g+50)/100),
                (byte)((keep*p.b+strength*d.b+50)/100),p.a);
        }
    }
    static Color32[] Read(Texture2DArray src,int id){
        if(id<0 || id>=src.depth || !SystemInfo.supports2DArrayTextures ||
            (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes)==0)
            throw new InvalidOperationException("Unsupported biome texture copy");
        int w=src.width,h=src.height,mip=0;
        // Keep native slice numbers for the game's parallax lookup.
        while((long)w*h*src.depth>16000000 || (long)w*h>1048576){
            if(++mip>=src.mipmapCount) throw new InvalidOperationException("Biome texture exceeds budget");
            w=Math.Max(1,w/2);h=Math.Max(1,h/2);
        }
        var prior=RenderTexture.active;
        bool srgb=GL.sRGBWrite;
        Texture2D staging=null;
        RenderTexture rt=null;
        try {
            staging=new Texture2D(w,h,src.graphicsFormat,TextureCreationFlags.None);
            staging.Apply(false,true);
            Graphics.CopyTexture(src,id,mip,staging,0,0);
            rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,src.isDataSRGB?RenderTextureReadWrite.sRGB:RenderTextureReadWrite.Linear);
            GL.sRGBWrite=rt.sRGB;
            Graphics.Blit(staging,rt);
            RenderTexture.active=rt;
            if(!upload) upload=new Texture2D(w,h,TextureFormat.RGBA32,src.mipmapCount>1,!src.isDataSRGB);
            upload.ReadPixels(new Rect(0,0,w,h),0,0,false);
            var original=upload.GetPixels32();
            if(output) return original;
            result=new Color32[original.Length];
            var desc=new RenderTextureDescriptor(w,h,upload.graphicsFormat,0);
            desc.dimension=TextureDimension.Tex2DArray;
            desc.volumeDepth=src.depth;
            desc.useMipMap=upload.mipmapCount>1;
            desc.autoGenerateMips=false;
            desc.mipCount=upload.mipmapCount;
            output=new RenderTexture(desc);
            output.filterMode=src.filterMode;output.wrapMode=src.wrapMode;
            output.anisoLevel=src.anisoLevel;
            if(!output.Create() || output.graphicsFormat!=upload.graphicsFormat || output.mipmapCount!=upload.mipmapCount)
                throw new InvalidOperationException("Incompatible biome array target");
            source=src;revision=src.updateCount;
            slices=new Slices(src.depth);
            Debug.Log("[WorldBackgroundEditor] Luminance tint: slice "+id+" "+w+"x"+h);
            return original;
        } finally {
            RenderTexture.active=prior;GL.sRGBWrite=srgb;
            if(staging) Obj.Destroy(staging);
            if(rt) RenderTexture.ReleaseTemporary(rt);
        }
    }
    internal static void Bind(Material material,MaterialPropertyBlock block,int id,ImageSettings opt){
        if(!opt.Tinted || !retry.Ready(Time.realtimeSinceStartup)) return;
        try {
            var src=material.GetTexture("images") as Texture2DArray;
            if(!src) throw new InvalidOperationException("Missing BackWall images");
            if(src!=source || src.updateCount!=revision || !output || !output.IsCreated()) Release();
            if(slices==null || !slices.Matches(id,opt.StoredColor,opt.Strength)){
                var original=slices==null?null:slices.Get(id);
                if(original==null){
                    original=Read(src,id);
                    slices.Store(id,original);
                }
                Grade(original,result,opt.StoredColor,opt.Strength);
                upload.SetPixels32(result);upload.Apply(true,false);
                Graphics.CopyTexture(upload,0,output,id);
                slices.Mark(id,opt.StoredColor,opt.Strength);
            }
            block.SetTexture("images",output);
            retry.Reset();
        } catch(Exception ex){
            Release();retry.Fail(Time.realtimeSinceStartup);
            Debug.LogWarning("[WorldBackgroundEditor] Keeping native biome texture: "+ex);
        }
    }
    internal static void Clear(){Release();retry.Reset();}
    static void Release(){
        if(upload) Obj.Destroy(upload);
        if(output){output.Release();Obj.Destroy(output);}
        upload=null;output=null;source=null;
        result=null;slices=null;revision=0;
    }
 }
}
