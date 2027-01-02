using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Obj=UnityEngine.Object;

namespace WorldBackgroundEditor {
 // An isolated stencil, never the camera's depth/stencil buffer. The game ships
 // the UI alpha-test variant, so this path needs no external shader bundle.
 internal static class GpuMask {
    static Material write,erase,paint,blend,display;
    static Mesh quad;
    static Texture2D zones;
    static Color32[] pixels;
    static RenderTexture output;
    static Texture2D lastImage;
    static Rect lastView,lastRect;
    static bool failed,ready,invalid=true;
    static int lastOpacity=-1;
    static int lastBase=-1;
    internal static Color Tint(int opacity,bool hide){
        return new Color(1,1,1,hide?1:opacity*.01f);
    }
    static readonly Rect unit=new Rect(0,0,1,1);
    static readonly Color32 white=new Color32(255,255,255,255);

    static Material Pass(Shader shader,int value,bool drawing){
        var m=new Material(shader);
        m.SetInt("_Stencil",value);
        m.SetInt("_StencilComp",(int)(drawing?CompareFunction.Equal:CompareFunction.Always));
        m.SetInt("_StencilOp",(int)(drawing?StencilOp.Keep:StencilOp.Replace));
        m.SetInt("_StencilReadMask",255);
        m.SetInt("_StencilWriteMask",drawing?0:255);
        m.SetInt("_ColorMask",drawing?15:0);
        m.SetFloat("_UseUIAlphaClip",drawing?0:1);
        if(!drawing) m.EnableKeyword("UNITY_UI_ALPHACLIP");
        m.color=Color.white;
        return m;
    }
    static RenderTexture Target(int w,int h){
        var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        rt.name="WorldBackgroundEditor stencil";
        rt.wrapMode=TextureWrapMode.Clamp;
        rt.filterMode=FilterMode.Point;
        rt.antiAliasing=1;
        if(!rt.Create() || rt.depth<24){
            Obj.Destroy(rt);throw new InvalidOperationException("No stencil attachment");
        }
        return rt;
    }
    static void Init(){
        var shader=Shader.Find("UI/Default");
        var sprite=Shader.Find("Sprites/Default");
        if(!shader || !shader.isSupported || !sprite || !sprite.isSupported)
            throw new InvalidOperationException("Missing shader variant");
        write=Pass(shader,1,false);
        erase=Pass(shader,0,false);
        paint=Pass(shader,1,true);
        blend=Pass(shader,1,true);
        // Keep the opaque base alpha intact during image and shadow blending.
        blend.SetInt("_ColorMask",14); // RGB
        display=new Material(sprite);
        display.renderQueue=Underground.Queue;
        quad=new Mesh();
        quad.name="WorldBackgroundEditor GPU layer";
        quad.vertices=new[]{Vector3.zero,Vector3.up,new Vector3(1,1,0),Vector3.right};
        quad.colors32=new[]{white,white,white,white};
        quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
        quad.triangles=new[]{0,1,2,0,2,3};
        Probe();
        ready=true;
    }
    static void Bind(Material m,Texture texture){
        m.mainTexture=texture;
        if(!m.SetPass(0)) throw new InvalidOperationException("Stencil pass unavailable");
    }
    // GL.LoadOrtho uses bottom-left origin, just like cell and texture coordinates.
    static void Blit(Material m,Texture texture,Rect dest,Rect uv){
        Bind(m,texture);
        GL.Begin(GL.QUADS);
        try {
            GL.Color(Color.white);
            GL.TexCoord2(uv.xMin,uv.yMin);GL.Vertex3(dest.xMin,dest.yMin,0);
            GL.TexCoord2(uv.xMin,uv.yMax);GL.Vertex3(dest.xMin,dest.yMax,0);
            GL.TexCoord2(uv.xMax,uv.yMax);GL.Vertex3(dest.xMax,dest.yMax,0);
            GL.TexCoord2(uv.xMax,uv.yMin);GL.Vertex3(dest.xMax,dest.yMin,0);
        } finally {GL.End();}
    }
    static void Begin(RenderTexture rt){
        RenderTexture.active=rt;
        GL.sRGBWrite=rt.sRGB;
        GL.LoadOrtho();
        GL.Clear(true,true,Color.clear);
    }
    static void Probe(){
        var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;
        Texture2D source=null,read=null;
        RenderTexture rt=null;
        GL.PushMatrix();
        try {
            rt=Target(8,8);
            source=new Texture2D(2,2,TextureFormat.RGBA32,false);
            source.filterMode=FilterMode.Point;
            source.SetPixels(new[]{Color.red,Color.clear,Color.green,Color.blue});
            source.Apply(false);
            read=new Texture2D(8,8,TextureFormat.RGBA32,false);
            Begin(rt);
            Blit(write,Texture2D.whiteTexture,unit,unit);
            Begin(rt);
            Blit(write,source,unit,unit);
            Blit(erase,Texture2D.whiteTexture,new Rect(.5f,.5f,.5f,.5f),unit);
            Blit(paint,source,unit,unit);
            // Paint white over the lower right to expose a missing alpha-clip variant.
            Blit(paint,Texture2D.whiteTexture,new Rect(.5f,0,.5f,.5f),unit);
            read.ReadPixels(new Rect(0,0,8,8),0,0,false);
            var c=read.GetPixels32();
            if(!ProbeOK(c)) throw new InvalidOperationException("Stencil/alpha/orientation probe failed");
        } finally {
            GL.PopMatrix();RenderTexture.active=prior;GL.sRGBWrite=srgb;GL.InvalidateState();
            if(rt){rt.Release();Obj.Destroy(rt);}
            if(source) Obj.Destroy(source);
            if(read) Obj.Destroy(read);
        }
    }
    internal static bool ProbeOK(Color32[] c){
        return c!=null && c.Length==64 && c[9].r>220 && c[9].g<30 && c[9].a>220 &&
            c[49].g>220 && c[49].r<30 && c[49].a>220 && c[14].a<8 && c[54].a<8;
    }
    internal static Rect Relative(Rect region,Rect frame){
        return new Rect((region.x-frame.x)/frame.width,(region.y-frame.y)/frame.height,
            region.width/frame.width,region.height/frame.height);
    }
    internal static Rect Intersect(Rect a,Rect b){
        return Rect.MinMaxRect(Math.Max(a.xMin,b.xMin),Math.Max(a.yMin,b.yMin),
            Math.Min(a.xMax,b.xMax),Math.Min(a.yMax,b.yMax));
    }
    internal static void Fill(Color32[] buffer,int width,int left,int bottom,List<Rect> rows){
        Array.Clear(buffer,0,buffer.Length);
        foreach(var row in rows){
            int start=((int)row.y-bottom)*width+(int)row.x-left;
            int end=start+(int)row.width;
            for(int i=start;i<end;i++) buffer[i]=white;
        }
    }
    static void Upload(Rect world,List<Rect> rows){
        int w=(int)world.width,h=(int)world.height;
        if(!zones || zones.width!=w || zones.height!=h){
            if(zones) Obj.Destroy(zones);
            zones=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            zones.filterMode=FilterMode.Point;
            zones.wrapMode=TextureWrapMode.Clamp;
            pixels=new Color32[w*h];
        }
        Fill(pixels,w,(int)world.x,(int)world.y,rows);
        zones.SetPixels32(pixels);zones.Apply(false,false);
    }
    internal static void Punch(Texture2D mask,Rect bounds,Rect view){
        if(bounds.width>0 && bounds.height>0 && bounds.Overlaps(view))
            Blit(erase,mask,Relative(bounds,view),unit);
    }
    static void Compose(Texture2D image,Rect world,Rect view,Rect rect,List<Rect> edges,ImageSettings opt){
        var prior=RenderTexture.active;bool srgb=GL.sRGBWrite;
        GL.PushMatrix();
        try {
            Begin(output);
            var visible=Intersect(world,view);
            var picture=Intersect(visible,rect);
            var area=opt.Solid?visible:picture;
            if(area.width<=0 || area.height<=0) return;
            Rect dest=Relative(area,view);
            Blit(write,zones,dest,Relative(area,world));
            PodVista.Punch(view);
            if(opt.Solid){
                paint.color=opt.BaseColor();
                try {Blit(paint,Texture2D.whiteTexture,dest,unit);}
                finally {paint.color=Color.white;}
                if(image && picture.width>0 && picture.height>0){
                    blend.color=new Color(1,1,1,opt.Opacity*.01f);
                    try {Blit(blend,image,Relative(picture,view),Relative(picture,rect));}
                    finally {blend.color=Color.white;}
                }
            } else Blit(paint,image,dest,Relative(area,rect));
            if(edges.Count==0) return;
            Bind(opt.Solid?blend:paint,Texture2D.whiteTexture);
            GL.Begin(GL.QUADS);
            try {
                GL.TexCoord2(.5f,.5f);
                foreach(var edge in edges){
                    if(!edge.Overlaps(area)) continue;
                    var e=Relative(edge,view);
                    for(int i=0;i<4;i++){
                        float bottom=e.yMax-i*.25f*e.height,top=bottom-e.height*.25f;
                        GL.Color(new Color(0,0,0,1-Underground.Shade(i*.25f*edge.height)/255f));
                        GL.Vertex3(e.xMin,bottom,0);GL.Vertex3(e.xMax,bottom,0);
                        GL.Color(new Color(0,0,0,1-Underground.Shade((i+1)*.25f*edge.height)/255f));
                        GL.Vertex3(e.xMax,top,0);GL.Vertex3(e.xMin,top,0);
                    }
                }
            } finally {GL.End();}
        } finally {GL.PopMatrix();RenderTexture.active=prior;GL.sRGBWrite=srgb;GL.InvalidateState();}
    }
    internal static bool Fits(int w,int h,int max){
        return w>0 && h>0 && w<=max && h<=max && (long)w*h<=9000000;
    }
    static readonly List<Rect> edges=new List<Rect>();
    static bool announced;
    internal static bool TryDraw(Wallpaper.Layer layer,Texture2D image,Camera camera,int drawLayer,Rect world,Rect view,Rect r,
        List<Rect> terrain,ProcGen.SubWorld.ZoneType[] cells,bool dirty){
        if(failed) return false;
        // A second blend of translucent pixels would premultiply the alpha twice.
        if(image && !layer.Opaque){Fallback("image may have transparency");return false;}
        try {
            int w=camera.pixelWidth,h=camera.pixelHeight;
            // The base camera supplies projection, but TerrainBG dispatches the
            // Default layer to all eligible cameras, including additional passes.
            if(!Fits(w,h,SystemInfo.maxTextureSize)){
                w=Screen.width;h=Screen.height;
            }
            if(!Fits(w,h,SystemInfo.maxTextureSize) || view.width<=0 || view.height<=0){
                if(reported==null) Debug.Log("[WorldBackgroundEditor] Camera "+camera.pixelWidth+"x"+camera.pixelHeight+" screen "+w+"x"+h+" world view "+view+" max="+SystemInfo.maxTextureSize);
                Fallback("invalid viewport or texture budget");return false;
            }
            if(!ready){
                Debug.Log("[WorldBackgroundEditor] Starting GPU probe "+w+"x"+h+" layer="+drawLayer+" camera mask="+camera.cullingMask);
                Init();
            }
            if(!output || !output.IsCreated() || output.width!=w || output.height!=h){
                ReleaseTarget();output=Target(w,h);
            }
            if(dirty || invalid || !zones){
                Upload(world,terrain);
                edges.Clear();
                foreach(var row in terrain){
                    if(Underground.Exposed(cells,Grid.WidthInCells,(int)row.x,(int)row.y,(int)world.yMax))
                        edges.Add(new Rect(row.x,row.yMax-Underground.FadeDepth,row.width,Underground.FadeDepth));
                }
            }
            int baseRGB=layer.Options.Solid?layer.Options.BaseRGB:-1;
            bool opacityChanged=lastOpacity!=layer.Options.Opacity;
            bool baseChanged=baseRGB!=lastBase;
            if(invalid || dirty || !object.ReferenceEquals(lastImage,image) || view!=lastView || r!=lastRect ||
                baseChanged || (baseRGB>=0 && opacityChanged)){
                Compose(image,world,view,r,edges,layer.Options);
                lastImage=image;lastRect=r;lastView=view;invalid=false;
            }
            if(display.mainTexture!=output) display.mainTexture=output;
            if(opacityChanged || baseChanged){
                lastOpacity=layer.Options.Opacity;
                lastBase=baseRGB;
                display.color=Tint(lastOpacity,layer.Options.Solid);
            }
            var pos=new Vector3(view.x,view.y,Grid.GetLayerZ(Grid.SceneLayer.Background)-.001f);
            var transform=Matrix4x4.TRS(pos,Quaternion.identity,new Vector3(view.width,view.height,1));
            Graphics.DrawMesh(quad,transform,display,drawLayer);
            if(!announced){
                Debug.Log("[WorldBackgroundEditor] GPU stencil probe passed; underground GPU mask active "+w+"x"+h);
                announced=true;reported=null;
            }
            return true;
        }catch(Exception ex){
            Clear();failed=true;
            Debug.LogWarning("[WorldBackgroundEditor] GPU mask unavailable; using geometry: "+ex.Message);
            return false;
        }
    }
    static string reported;
    static void Fallback(string reason){
        Suspend();
        if(reported==reason) return;
        reported=reason;announced=false;
        Debug.Log("[WorldBackgroundEditor] Using geometry: "+reason);
    }
    static void ReleaseTarget(){
        if(output){output.Release();Obj.Destroy(output);}
        output=null;invalid=true;lastImage=null;
    }
    internal static void Suspend(){if(output) ReleaseTarget();}
    internal static void Clear(){
        ReleaseTarget();
        if(write) Obj.Destroy(write);
        if(erase) Obj.Destroy(erase);
        if(paint) Obj.Destroy(paint);
        if(blend) Obj.Destroy(blend);
        if(display) Obj.Destroy(display);
        if(quad) Obj.Destroy(quad);
        if(zones) Obj.Destroy(zones);
        write=erase=paint=blend=display=null;quad=null;zones=null;pixels=null;
        lastOpacity=lastBase=-1;reported=null;edges.Clear();announced=failed=ready=false;
    }
 }
}