using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Obj=UnityEngine.Object;

namespace WorldBackgroundEditor {
 internal static class WallpaperPanel {
    static RectTransform panel,body;
    static LocText sample;
    static bool ground;
    static readonly List<Image> buttons=new List<Image>();
    static readonly List<Slider> sliders=new List<Slider>();
    static readonly List<TextMeshProUGUI> numbers=new List<TextMeshProUGUI>();
    static int buttonIndex,sliderIndex;
    static TextMeshProUGUI caption,directory,scenery;
    static Wallpaper.Layer Layer {get{return ground?Wallpaper.Ground:Wallpaper.Space;}}
    static ImageSettings Opt {get{return Layer.Options;}}
    static string T(string zh,string en){return NativeOptions.T(zh,en);}
    static RectTransform Box(Transform p,float x,float y,float w,float h,string color) {
        return NativeOptions.Box(p,"ImageEditor",x,y,w,h,color);
    }
    static TextMeshProUGUI Text(Transform p,string s,float x,float y,float width,int size) {
        var t=NativeOptions.Label(p,sample,s,x,y,width,size);
        t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;
        return t;
    }
    static void Button(string title,float x,float y,float width,System.Action run,bool active=false) {
        int index=buttonIndex++;
        if(index<buttons.Count){
            Color tint;
            ColorUtility.TryParseHtmlString(active?"#A44470":"#41495D",out tint);
            buttons[index].color=tint;
            return;
        }
        var r=Box(body,x,y,width,32,active?"#A44470":"#41495D");
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();
        buttons.Add(r.GetComponent<Image>());
        Text(r,title,0,0,width-4,14);
        b.onClick.AddListener(delegate {
            try{run();}catch(Exception e){Layer.Fail(e);}
            if(panel) Refresh();
        });
    }
    static void Range(string title,float y,int min,int max,int value,System.Action<int> set) {
        int index=sliderIndex++;
        if(index<sliders.Count){
            sliders[index].SetValueWithoutNotify(value);
            numbers[index].text=value+"%";
            return;
        }
        Text(body,title,-126,y,86,14);
        var number=Text(body,value+"%",139,y,58,14);
        var row=Box(body,13,y,186,32,"#00000000");
        Box(row,0,0,172,6,"#10141E");
        var fill=Box(Box(row,0,0,172,6,null),0,0,0,0,"#52C6CC");
        var handle=Box(Box(row,0,0,172,21,null),0,0,12,0,"#FFFFFF");
        var slider=row.gameObject.AddComponent<Slider>();
        sliders.Add(slider);numbers.Add(number);
        slider.minValue=min;slider.maxValue=max;slider.wholeNumbers=true;
        slider.fillRect=fill;slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();
        slider.value=value;
        slider.onValueChanged.AddListener(delegate(float n){set((int)n);number.text=((int)n)+"%";});
    }
    internal static void Close() {
        if(panel) {panel.gameObject.SetActive(false);Obj.Destroy(panel.gameObject);}
        panel=null;body=null;sample=null;
        ClearControls();
    }
    static void ClearControls(){
        buttons.Clear();sliders.Clear();numbers.Clear();
        caption=directory=scenery=null;
    }
    internal static void Toggle() {
        if(panel){Wallpaper.Save();Close();return;}
        var plan=PlanScreen.Instance;
        if(!plan || !plan.PlanCategoryLabel) return;
        sample=plan.PlanCategoryLabel;
        var canvas=plan.GetComponentInParent<Canvas>();
        if(!canvas) return;
        var host=(RectTransform)canvas.rootCanvas.transform;
        panel=Box(host,0,0,354,508,"#202331");
        panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(1,.5f);
        panel.anchoredPosition=new Vector2(-18,0);
        panel.localScale=Vector3.one*Mathf.Min(1f,host.rect.height/544f);
        panel.SetAsLastSibling();
        Wallpaper.Space.CheckFile();Wallpaper.Ground.CheckFile();
        Layer.Scan();
        Refresh();
    }
    static void Step(int dir) {
        Layer.Scan();
        var files=Layer.Files;
        if(files.Count==0){Layer.Error=T("目录内没有 PNG 或 JPEG 图片","No PNG or JPEG files");return;}
        int i=files.IndexOf(Layer.Selection);
        if(i<0) i=dir>0?-1:0;
        Layer.Queue(files[(i+dir+files.Count)%files.Count]);
    }
    static void ChooseFolder(){
        var path=ImagePicker.Directory(Layer.Folder);
        if(path==null) return;
        if(!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
        Layer.Folder=path;
        Layer.Scan();
    }
    static void ChooseFile(){
        var path=ImagePicker.File(Layer.Folder);
        if(path!=null) Layer.Select(Wallpaper.Id(path));
    }
    internal static void RefreshIfOpen(){if(panel) Refresh();}
    static void Refresh() {
        if(!body){ClearControls();body=Box(panel,0,0,354,508,null);}
        buttonIndex=sliderIndex=0;
        Button(T("太空背景","Space"),-84,229,162,delegate{ground=false;Layer.Scan();},!ground);
        Button(T("地下背景","Underground"),84,229,162,delegate{ground=true;Layer.Scan();},ground);
        string name=Layer.Selection==Wallpaper.Space.First?T("星环","Rings"):
            Layer.Selection==Wallpaper.Space.Second?T("极光","Aurora"):
            Layer.Selection==Wallpaper.Ground.First?T("幽铃蕨林","Bell Ferns"):
            Layer.Selection==Wallpaper.Ground.Second?T("金苔密林","Golden Moss"):Path.GetFileName(Layer.Selection);
        if(!caption) caption=Text(body,"",0,184,224,16);
        caption.text=Layer.Selected?name:T("原版背景","Original");
        Button("<",-145,184,42,delegate{Step(-1);});
        Button(">",145,184,42,delegate{Step(1);});
        Button(T("原版","Original"),-84,143,162,delegate{Layer.Original();},!Layer.Selected);
        Button(T("新版","Custom"),84,143,162,delegate{Layer.Select(Layer.Selection);},Layer.Selected);
        Button(T("更换图片目录","Change folder"),-84,101,162,ChooseFolder);
        Button(T("更换图片","Choose image"),84,101,162,ChooseFile);
        string dir=Layer.Folder;
        if(!directory) directory=Text(body,"",0,65,338,14);
        directory.text=Layer.Error!=""?Layer.Error:(dir.Length>38?"…"+dir.Substring(dir.Length-37):dir);
        Button(T("跟随屏幕","Screen"),-84,26,162,delegate{Opt.Map=false;},!Opt.Map);
        Button(T("固定地图","Map"),84,26,162,delegate{Opt.Map=true;},Opt.Map);
        Range(T("缩放","Zoom"),-18,10,400,Opt.Zoom,delegate(int n){Opt.Zoom=n;});
        Range(T("水平位置","Horizontal"),-56,-100,100,Opt.X,delegate(int n){Opt.X=n;});
        Range(T("垂直位置","Vertical"),-94,-100,100,Opt.Y,delegate(int n){Opt.Y=n;});
        Range(T("不透明度","Opacity"),-132,0,100,Opt.Opacity,delegate(int n){Opt.Opacity=n;});
        bool cover=ground?Opt.CoverPodVista:Opt.CoverPlanet;
        if(!scenery) scenery=Text(body,"",-111,-171,113,14);
        scenery.text=ground?T("打印舱布景","Pod scenery"):T("背景星球","Planet");
        Button(T("保留","Keep"),0,-171,102,delegate{if(ground) Opt.CoverPodVista=false;else Opt.CoverPlanet=false;},!cover);
        Button(T("覆盖","Cover"),112,-171,102,delegate{if(ground) Opt.CoverPodVista=true;else Opt.CoverPlanet=true;},cover);
        Button(T("重置位置和大小","Reset layout"),-84,-212,162,delegate{Layer.ResetLayout();});
        Button(T("保存并关闭","Save and close"),84,-212,162,delegate{Wallpaper.Save();Close();},true);
    }
 }
}
