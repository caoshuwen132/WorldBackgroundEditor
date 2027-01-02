using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace WorldBackgroundEditor {
 [HarmonyPatch(typeof(Vista),"OnSpawn")]
 internal static class PodVista {
    sealed class Entry {
        internal SpriteRenderer renderer;
        internal Sprite sprite;
        internal Texture2D gpu;
        internal Bounds bounds;
        internal readonly List<Rect> runs=new List<Rect>();
        internal bool visible;
    }
    // The vanilla outline extends outside the fill sprite. Grow the silhouette
    // locally, including concavities, rather than scaling the entire sprite.
    internal const int Margin=3;
    internal static Color32[] OutlineMask(Color32[] src,int w,int h){
        bool alpha=false;
        foreach(var p in src) if(p.a<32){alpha=true;break;}
        int stride=w+2*Margin;
        var dst=new Color32[stride*(h+2*Margin)];
        var white=new Color32(255,255,255,255);
        // Read only the source so newly added pixels cannot spread recursively.
        for(int y=0;y<h;y++) for(int x=0;x<w;x++){
            int i=y*w+x;
            if(!Inside(src[i],alpha)) continue;
            int center=(y+Margin)*stride+x+Margin;
            dst[center]=white;
            if(x>0 && x<w-1 && y>0 && y<h-1 &&
                Inside(src[i-1],alpha) && Inside(src[i+1],alpha) &&
                Inside(src[i-w],alpha) && Inside(src[i+w],alpha)) continue;
            for(int dy=-Margin;dy<=Margin;dy++) for(int dx=-Margin;dx<=Margin;dx++)
                if(dx*dx+dy*dy<=Margin*Margin) dst[center+dy*stride+dx]=white;
        }
        return dst;
    }
    static bool Inside(Color32 p,bool alpha){return alpha?p.a>=32:p.r>=128;}
    static Bounds ProtectedBounds(Bounds original,Texture2D mask){
        if(mask){
            var size=original.size;
            size.x*=mask.width/(float)(mask.width-2*Margin);
            size.y*=mask.height/(float)(mask.height-2*Margin);
            original.size=size;
        }
        return original;
    }
    static readonly List<Entry> entries=new List<Entry>();
    static bool active,dirty,covered;
    static readonly List<SpriteRenderer> hidden=new List<SpriteRenderer>();
    static void Hide(SpriteRenderer sr){
        if(!sr || sr.forceRenderingOff) return;
        sr.forceRenderingOff=true;
        hidden.Add(sr);
    }
    static void HideVista(VistaLayers v){
        Hide(v.mask);
        Hide(v.border);
        if(v.layers!=null) foreach(var sr in v.layers) Hide(sr);
    }
    static void Restore(){
        foreach(var sr in hidden) if(sr) sr.forceRenderingOff=false;
        hidden.Clear();
        covered=false;
    }
    static bool Prepare(){
        var field=AccessTools.Field(typeof(Vista),"vistaLayers");
        return field!=null && field.FieldType==typeof(VistaLayers) && AccessTools.Method(typeof(Vista),"OnSpawn")!=null;
    }
    static void Postfix(Vista __instance,VistaLayers ___vistaLayers){
        if(!___vistaLayers || !__instance.anchorToPrintingPod) return;
        Track(___vistaLayers);
        if(covered) HideVista(___vistaLayers);
    }
    static void Track(VistaLayers vista){
        var renderer=vista.mask;
        if(!renderer) return;
        foreach(var e in entries) if(e.renderer==renderer) return;
        entries.Add(new Entry{renderer=renderer});
        dirty=true;
    }
    // Read once per sprite. The native texture may be non-readable or atlased.
    static void Read(Sprite sprite,Entry entry){
        var tex=sprite.texture;
        var rect=sprite.textureRect;
        int w=Math.Max(1,Math.Min(768,(int)rect.width));
        int h=Math.Max(1,Math.Min(512,(int)rect.height));
        var old=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
        Texture2D copy=null;
        try {
            Graphics.Blit(tex,rt,new Vector2(rect.width/tex.width,rect.height/tex.height),
                new Vector2(rect.x/tex.width,rect.y/tex.height));
            RenderTexture.active=rt;
            copy=new Texture2D(w,h,TextureFormat.RGBA32,false);
            copy.ReadPixels(new Rect(0,0,w,h),0,0,false);
            var pixels=OutlineMask(copy.GetPixels32(),w,h);
            w+=2*Margin;h+=2*Margin;
            Raster(pixels,w,h,entry.runs);
            if(entry.runs.Count==0) return;
            Obj.Destroy(copy);
            copy=new Texture2D(w,h,TextureFormat.RGBA32,false);
            copy.SetPixels32(pixels);copy.filterMode=FilterMode.Point;copy.wrapMode=TextureWrapMode.Clamp;
            copy.Apply(false,true);
            entry.gpu=copy;copy=null;
        } finally {
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            if(copy) Obj.Destroy(copy);
        }
    }
    internal static void Raster(Color32[] pixels,int w,int h,List<Rect> runs){
        runs.Clear();
        bool alpha=false;
        foreach(var p in pixels) if(p.a<32){alpha=true;break;}
        for(int y=0;y<h;y++){
            int start=-1;
            int rowStart=runs.Count;
            for(int x=0;x<=w;x++){
                bool inside=false;
                if(x<w){
                    var p=pixels[y*w+x];
                    inside=alpha?p.a>=32:p.r>=128;
                }
                if(inside && start<0) start=x;
                if(!inside && start>=0){
                    var span=Rect.MinMaxRect((float)start/w,(float)y/h,(float)x/w,(float)(y+1)/h);
                    // Coalesce consecutive single-run rows with identical edges.
                    runs.Add(span);
                    start=-1;
                }
            }
            if(rowStart>0 && runs.Count==rowStart+1){
                var prev=runs[rowStart-1];var next=runs[rowStart];
                if(prev.x==next.x && prev.width==next.width && prev.yMax==next.yMin){
                    prev.yMax=next.yMax;runs[rowStart-1]=prev;runs.RemoveAt(rowStart);
                }
            }
        }
    }
    internal enum Mode { Native, Masked, Hidden }
    internal static Mode Resolve(bool drawing,bool off){
        return off?Mode.Hidden:drawing?Mode.Masked:Mode.Native;
    }
    internal static bool Update(bool visible,bool cover){
        var mode=Resolve(visible,cover);
        bool keep=mode==Mode.Masked;
        bool hide=mode==Mode.Hidden;
        if(keep!=active || hide!=covered){
            if(covered) Restore();
            covered=hide;
            active=keep;dirty=true;

            if(keep || hide){
                foreach(var v in Obj.FindObjectsByType<VistaLayers>(FindObjectsSortMode.None)){
                    var parent=v.GetComponentInParent<Vista>();
                    if(parent && !parent.anchorToPrintingPod) continue;
                    Track(v);
                    if(hide) HideVista(v);
                }
                Debug.Log("[WorldBackgroundEditor] Pod vista masks: "+entries.Count+" hidden sprites: "+hidden.Count);
            }
        }
        for(int i=entries.Count-1;keep && i>=0;i--){
            var e=entries[i];
            var sr=e.renderer;
            if(!sr){if(e.gpu) Obj.Destroy(e.gpu);entries.RemoveAt(i);dirty=true;continue;}
            bool show=sr.gameObject.activeInHierarchy && sr.sprite;
            if(show!=e.visible){dirty=true;e.visible=show;}
            if(!show) continue;

            if(sr.sprite!=e.sprite){
                e.sprite=sr.sprite;dirty=true;
                if(e.gpu) Obj.Destroy(e.gpu);
                e.gpu=null;
                try {Read(e.sprite,e);}
                catch(Exception ex){e.runs.Clear();Debug.LogWarning("[WorldBackgroundEditor] Vista mask: "+ex.Message);}
                if(e.runs.Count==0) e.runs.Add(new Rect(0,0,1,1));
                Debug.Log("[WorldBackgroundEditor] Vista "+e.sprite.name+" outline margin="+Margin+" strips="+e.runs.Count+" bounds="+sr.bounds);
            }
            var bounds=ProtectedBounds(sr.bounds,e.gpu);
            if(e.bounds!=bounds){e.bounds=bounds;dirty=true;}
        }
        bool changed=dirty;dirty=false;return changed;
    }
    // Cut scanlines from only the strips intersecting the sprite. Keep UVs in world space.
    internal static void Clip(List<Rect> strips){
        if(!active) return;
        foreach(var e in entries){
            if(!e.visible) continue;
            var min=e.bounds.min;var size=e.bounds.size;
            if(size.x<=0 || size.y<=0) continue;
            bool hit=false;
            foreach(var r in strips) if(r.xMax>min.x && r.xMin<min.x+size.x && r.yMax>min.y && r.yMin<min.y+size.y){hit=true;break;}
            if(!hit) continue;
            float low=float.MaxValue,high=float.MinValue;
            foreach(var p in strips){low=Math.Min(low,p.yMin);high=Math.Max(high,p.yMax);}
            foreach(var run in e.runs){
                if(min.y+size.y*run.yMin>=high) break;
                if(min.y+size.y*run.yMax<=low) continue;
                var hole=Rect.MinMaxRect(min.x+size.x*run.xMin,min.y+size.y*run.yMin,
                    min.x+size.x*run.xMax,min.y+size.y*run.yMax);
                Subtract(strips,hole);
            }
        }
    }
    internal static void Subtract(List<Rect> parts,Rect hole){
        for(int i=parts.Count-1;i>=0;i--){
            var p=parts[i];
            if(!p.Overlaps(hole)) continue;
            parts[i]=parts[parts.Count-1];parts.RemoveAt(parts.Count-1);
            float y=Math.Max(p.yMin,hole.yMin),top=Math.Min(p.yMax,hole.yMax);
            if(p.yMin<y) parts.Add(Rect.MinMaxRect(p.xMin,p.yMin,p.xMax,y));
            if(top<p.yMax) parts.Add(Rect.MinMaxRect(p.xMin,top,p.xMax,p.yMax));
            if(p.xMin<hole.xMin) parts.Add(Rect.MinMaxRect(p.xMin,y,hole.xMin,top));
            if(hole.xMax<p.xMax) parts.Add(Rect.MinMaxRect(hole.xMax,y,p.xMax,top));
        }
    }
    internal static void Punch(Rect view){
        if(!active) return;
        foreach(var e in entries){
            if(!e.visible) continue;
            var b=e.bounds;
            if(!e.gpu) throw new InvalidOperationException("No pod mask texture");
            GpuMask.Punch(e.gpu,new Rect(b.min.x,b.min.y,b.size.x,b.size.y),view);
        }
    }
    internal static void Clear(){
        Restore();
        foreach(var e in entries){if(e.gpu) Obj.Destroy(e.gpu);}
        entries.Clear();active=false;dirty=false;
    }
 }
}
