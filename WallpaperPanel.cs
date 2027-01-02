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
    static bool ground,editing;
    static int previousRGB,previousStrength;
    static Image swatch;
    static TextMeshProUGUI swatchLabel;
    static void UpdateSwatch(){
        var c=Opt.BaseColor();
        swatch.color=c;
        swatchLabel.color=c.grayscale>.55f?Color.black:Color.white;
    }
    static ColorPalette palette;
    static int rgbStart;
    static void Pick(int rgb){
        if(!editing || !ground || !panel) return;
        Opt.StoredColor=rgb;
        UpdateSwatch();
        for(int i=0;i<3;i++){
            int n=(rgb>>(16-8*i))&255;
            sliders[rgbStart+i].SetValueWithoutNotify(n);
            numbers[rgbStart+i].text=n.ToString();
        }
    }
    static RectTransform rgbRows,side,strengthRow;
    static void ToggleColor(){
        if(!editing){previousRGB=Opt.StoredColor;previousStrength=Opt.Strength;}
        editing=!editing;
    }
    static void Channel(int shift,int value){
        if(!ground || !editing) return;
        Opt.SetChannel(shift,value);
        if(palette!=null) palette.Sync(Opt.CurrentRGB);
        UpdateSwatch();
    }
    static readonly List<TextMeshProUGUI> buttonLabels=new List<TextMeshProUGUI>();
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
    static void Button(string title,float x,float y,float width,System.Action run,bool active=false,RectTransform parent=null) {
        int index=buttonIndex++;
        if(index<buttons.Count){
            Color tint;
            ColorUtility.TryParseHtmlString(active?"#A44470":"#41495D",out tint);
            buttons[index].color=tint;
            if(buttonLabels[index].text!=title) buttonLabels[index].text=title;
            buttons[index].rectTransform.anchoredPosition=new Vector2(x,y);
            return;
        }
        var r=Box(parent??body,x,y,width,32,active?"#A44470":"#41495D");
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();
        buttons.Add(r.GetComponent<Image>());
        buttonLabels.Add(Text(r,title,0,0,width-4,14));
        b.onClick.AddListener(delegate {
            try{run();}catch(Exception e){Layer.Fail(e);}
            if(panel) Refresh();
        });
    }
    static void Range(string title,float y,int min,int max,int value,System.Action<int> set,string channelColor=null,RectTransform container=null) {
        var parent=container??(channelColor==null?body:rgbRows);
        string suffix=channelColor==null?"%":"";
        int index=sliderIndex++;
        if(index<sliders.Count){
            sliders[index].SetValueWithoutNotify(value);
            numbers[index].text=value+suffix;
            return;
        }
        Text(parent,title,-126,y,86,14);
        var number=Text(parent,value+suffix,139,y,58,14);
        var row=Box(parent,13,y,186,32,"#00000000");
        Box(row,0,0,172,6,"#10141E");
        var fill=Box(Box(row,0,0,172,6,null),0,0,0,0,channelColor??"#52C6CC");
        var handle=Box(Box(row,0,0,172,21,null),0,0,12,0,"#FFFFFF");
        var slider=row.gameObject.AddComponent<Slider>();
        sliders.Add(slider);numbers.Add(number);
        slider.minValue=min;slider.maxValue=max;slider.wholeNumbers=true;
        slider.fillRect=fill;slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();
        slider.value=value;
        slider.onValueChanged.AddListener(delegate(float n){set((int)n);number.text=((int)n)+suffix;});
    }
    internal static void Close() {
        if(panel) {panel.gameObject.SetActive(false);Obj.Destroy(panel.gameObject);}
        panel=null;body=null;sample=null;
        ClearControls();
    }
    static void ClearControls(){
        if(palette!=null){palette.Release();palette=null;}
        swatch=null;swatchLabel=null;rgbRows=side=strengthRow=null;editing=false;
        buttons.Clear();buttonLabels.Clear();sliders.Clear();numbers.Clear();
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
        bool showColor=ground && Opt.HideBiomes;
        bool native=showColor && Opt.BiomePreset>=0;
        if(!showColor) editing=false;
        float extra=native?205:showColor?82:ground?41:0;
        panel.sizeDelta=new Vector2(354,508+extra);
        body.anchoredPosition=new Vector2(0,extra*.5f);
        var host=((RectTransform)panel.parent).rect;
        float scale=Mathf.Min(1f,host.height/(544f+extra));
        if(editing) scale=Mathf.Min(scale,(host.width-18)/720f);
        panel.localScale=Vector3.one*scale;
        Button(T("太空背景","Space"),-84,229,162,delegate{ground=false;Layer.Scan();},!ground);
        Button(T("地下背景","Underground"),84,229,162,delegate{ground=true;Layer.Scan();},ground);
        string name=Layer.Selection==Wallpaper.Space.First?T("星环","Rings"):
            Layer.Selection==Wallpaper.Space.Second?T("极光","Aurora"):
            Layer.Selection==Wallpaper.Ground.First?T("幽铃蕨林","Bell Ferns"):
            Layer.Selection==Wallpaper.Ground.Second?T("金苔密林","Golden Moss"):Path.GetFileName(Layer.Selection);
        if(!caption) caption=Text(body,"",0,184,224,16);
        caption.text=Layer.Selected?name:T("图片已关闭","Image off");
        Button("<",-145,184,42,delegate{Step(-1);});
        Button(">",145,184,42,delegate{Step(1);});
        Button(T("关闭图片","Image off"),-84,143,162,delegate{Layer.Original();},!Layer.Selected);
        Button(T("开启图片","Image on"),84,143,162,delegate{Layer.Select(Layer.Selection);},Layer.Selected);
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
        Button(ground?T("打开","On"):T("保留","Keep"),0,-171,102,delegate{if(ground) Opt.CoverPodVista=false;else Opt.CoverPlanet=false;},!cover);
        Button(ground?T("关闭","Off"):T("覆盖","Cover"),112,-171,102,delegate{if(ground) Opt.CoverPodVista=true;else Opt.CoverPlanet=true;},cover);
        Button(T("重置位置和大小","Reset layout"),-84,-212-extra,162,delegate{Layer.ResetLayout();});
        Button(T("保存并关闭","Save and close"),84,-212-extra,162,delegate{Wallpaper.Save();Close();},true);
        // Append after shared controls so their cached callbacks keep stable indices.
        Button(T("原版底色","Original"),-111,-212,102,delegate{Opt.HideBiomes=false;},!showColor);
        Button(T("纯色","Solid"),0,-212,102,delegate{
            editing=false;Opt.HideBiomes=true;Opt.BiomePreset=-1;
        },showColor && !native);
        Button(T("生态预设","Presets"),112,-212,102,delegate{
            editing=false;Opt.HideBiomes=true;
            if(Opt.BiomePreset<0) Opt.BiomePreset=0;
        },native);
        for(int i=buttonIndex-3;i<buttonIndex;i++) buttons[i].gameObject.SetActive(ground);
        Button(native?BackgroundPicker.Name(Opt.BiomePreset):"",-111,-253,102,ToggleColor,editing);
        swatch=buttons[buttonIndex-1];
        swatchLabel=buttonLabels[buttonIndex-1];
        if(showColor) UpdateSwatch();
        Button(T("调色盘","Palette"),0,-253,102,ToggleColor,editing);
        buttonLabels[buttonIndex-1].fontSize=12;
        Button(T("恢复原色","Reset color"),112,-253,102,delegate{Opt.StoredColor=Opt.BiomePreset<0?ImageSettings.Sand:-1;Opt.Strength=48;});
        for(int i=buttonIndex-3;i<buttonIndex;i++) buttons[i].gameObject.SetActive(showColor);
        // Keep the strength control before RGB, even when hidden, for stable slider indices.
        if(!strengthRow) strengthRow=Box(body,0,-294,338,32,null);
        strengthRow.gameObject.SetActive(native);
        Range(T("调色强度","Tint"),0,0,100,Opt.Strength,delegate(int n){
            if(!ground || Opt.BiomePreset<0) return;
            if(Opt.StoredColor<0) Opt.StoredColor=Opt.CurrentRGB;
            Opt.Strength=n;
        },null,strengthRow);
        if(!side) side=Box(panel,-365,0,354,458,"#202331");
        side.gameObject.SetActive(editing);
        if(!rgbRows) rgbRows=Box(side,0,-119,338,114,null);
        rgbRows.gameObject.SetActive(editing);
        if(editing){
            if(palette==null) palette=new ColorPalette(side,Pick);
            int rgb=Opt.CurrentRGB;
            palette.Sync(rgb);
            rgbStart=sliderIndex;
            Range(T("红","Red"),38,0,255,rgb>>16,delegate(int n){Channel(16,n);},"#E66A70");
            Range(T("绿","Green"),0,0,255,(rgb>>8)&255,delegate(int n){Channel(8,n);},"#68C88E");
            Range(T("蓝","Blue"),-38,0,255,rgb&255,delegate(int n){Channel(0,n);},"#639CF2");
        }
        if(palette!=null) palette.Show(editing);
        Button(T("还原调色前","Revert color"),-84,-201,162,delegate{Opt.StoredColor=previousRGB;Opt.Strength=previousStrength;editing=false;},false,side);
        Button(T("收起调色","Collapse"),84,-201,162,ToggleColor,false,side);
        buttons[buttonIndex-2].gameObject.SetActive(editing);
        buttons[buttonIndex-1].gameObject.SetActive(editing);
        for(int i=0;i<BackgroundPicker.Count;i++){
            int preset=i;
            Button(BackgroundPicker.Name(i),(i%4-1.5f)*84,-335-41*(i/4),79,
                delegate{
                    if(Opt.BiomePreset==preset) return;
                    Opt.BiomePreset=preset;
                    previousRGB=Opt.StoredColor;
                    previousStrength=Opt.Strength;
                },native && Opt.BiomePreset==i);
            buttons[buttonIndex-1].gameObject.SetActive(native);
            buttonLabels[buttonIndex-1].fontSize=12;
        }
    }
 }
}