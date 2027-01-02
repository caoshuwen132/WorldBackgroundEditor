using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorldBackgroundEditor {
 internal sealed class ColorDrag : MonoBehaviour, IPointerDownHandler, IDragHandler, IInitializePotentialDragHandler {
    internal System.Action<float,float> apply;
    public void OnInitializePotentialDrag(PointerEventData e){e.useDragThreshold=false;}
    public void OnPointerDown(PointerEventData e){OnDrag(e);}
    public void OnDrag(PointerEventData e){
        if(e.button!=PointerEventData.InputButton.Left || apply==null) return;
        var rect=(RectTransform)transform;
        Vector2 p;
        if(RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out p)){
            var r=rect.rect;
            apply(Mathf.Clamp01((p.x-r.xMin)/r.width),Mathf.Clamp01((p.y-r.yMin)/r.height));
        }
    }
 }
 internal sealed class ColorPalette {
    readonly RectTransform root,cross,mark;
    readonly Texture2D field,bar;
    readonly Color32[] ramp=new Color32[256];
    readonly System.Action<int> changed;
    float hue,sat,light;
    int current=-1;
    static int Byte(double v){return Math.Max(0,Math.Min(255,(int)(v*255+.5)));}
    static double Wave(double h){return Math.Max(0,Math.Min(1,Math.Abs(h%6-3)-1));}
    internal static int RGB(double h,double s,double l){
        double c=(1-Math.Abs(2*l-1))*s,m=l-c*.5;
        h*=6;
        return (Byte(m+c*Wave(h))<<16)|(Byte(m+c*Wave(h+4))<<8)|Byte(m+c*Wave(h+2));
    }
    internal static void Decode(int rgb,ref float h,ref float s,out float l){
        float r=(rgb>>16)/255f,g=(rgb>>8&255)/255f,b=(rgb&255)/255f;
        float hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b)),d=hi-lo;
        l=(hi+lo)*.5f;
        // Preserve the last hue at gray and both coordinates at black or white.
        if(d==0){if(l>0 && l<1) s=0;return;}
        s=Math.Min(1,d/(1-Math.Abs(2*l-1)));
        float sector=hi==r?(g-b)/d:hi==g?2+(b-r)/d:4+(r-g)/d;
        h=(sector<0?sector+6:sector)/6;
    }
    static Color32 Pixel(int rgb){return new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);}
    static RectTransform Box(Transform p,float x,float y,float w,float h,string color){
        return NativeOptions.Box(p,"Palette",x,y,w,h,color);
    }
    Texture2D Area(int w,int x,int width,System.Action<float,float> pick){
        var rect=Box(root,x,0,width,256,null);
        var tex=new Texture2D(w,256,TextureFormat.RGBA32,false);
        tex.wrapMode=TextureWrapMode.Clamp;
        rect.gameObject.AddComponent<RawImage>().texture=tex;
        rect.gameObject.AddComponent<ColorDrag>().apply=pick;
        return tex;
    }
    public ColorPalette(Transform parent,System.Action<int> onChange){
        changed=onChange;
        root=Box(parent,0,81,320,282,"#202331");
        field=Area(256,-18,256,delegate(float x,float y){hue=x;sat=y;Pick(true);});
        var pixels=new Color32[256*256];
        for(int y=0;y<256;y++) for(int x=0;x<256;x++) pixels[y*256+x]=Pixel(RGB(x/255d,y/255d,.5));
        field.SetPixels32(pixels);field.Apply(false,true);
        bar=Area(1,132,20,delegate(float x,float y){light=y;Pick(false);});
        cross=Box(root,0,0,0,0,null);
        foreach(int sign in new[]{-1,1}) foreach(int size in new[]{3,1}){
            string ink=size==3?"#000000":"#FFFFFF";
            Box(cross,sign*7,0,6,size,ink).GetComponent<Image>().raycastTarget=false;
            Box(cross,0,sign*7,size,6,ink).GetComponent<Image>().raycastTarget=false;
        }
        mark=Box(root,132,0,26,5,"#000000");
        mark.GetComponent<Image>().raycastTarget=false;
        Box(mark,0,0,24,2,"#FFFFFF").GetComponent<Image>().raycastTarget=false;
    }
    void Pick(bool updateRamp){
        current=RGB(hue,sat,light);
        Draw(updateRamp);
        changed(current);
    }
    void Draw(bool updateRamp){
        cross.anchoredPosition=new Vector2(-146+256*hue,-128+256*sat);
        mark.anchoredPosition=new Vector2(132,-128+256*light);
        if(!updateRamp) return;
        for(int i=0;i<256;i++) ramp[i]=Pixel(RGB(hue,sat,i/255d));
        bar.SetPixels32(ramp);bar.Apply(false,false);
    }
    public void Sync(int rgb){
        if(current==rgb) return;
        current=rgb;
        Decode(rgb,ref hue,ref sat,out light);
        Draw(true);
    }
    public void Show(bool visible){root.gameObject.SetActive(visible);}
    public void Release(){UnityEngine.Object.Destroy(field);UnityEngine.Object.Destroy(bar);}
 }
}
