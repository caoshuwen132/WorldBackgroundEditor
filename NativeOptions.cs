using UnityEngine.UI;
using TMPro;
using UnityEngine;
using HarmonyLib;
using System.Reflection;
using Newtonsoft.Json;

namespace WorldBackgroundEditor {
static class NativeOptions {
    const string Pref="CSW.WorldBackgroundEditor.Options";
    static bool Chinese { get { return (Localization.GetCurrentLanguageCode() ?? "").StartsWith("zh"); } }
    internal static string T(string zh,string en) { return Chinese ? zh : en; }
    internal static void Load(string folder) {
        try {
            var json=PlayerPrefs.GetString(Pref,"");
            if(json=="") json=PlayerPrefs.GetString("CSW.FlatSpace.Options","");
            var file=System.IO.Path.Combine(folder,"config.json");
            if(json=="" && System.IO.File.Exists(file)) json=System.IO.File.ReadAllText(file);
            var opt=JsonConvert.DeserializeObject<HeightOptions>(json) ?? new HeightOptions();
            opt.OnOptionsChanged();
        } catch(System.Exception e) { Debug.LogWarning("[WorldBackgroundEditor] Settings: "+e); }
    }
    static void Save(HeightOptions opt) {
        opt.OnOptionsChanged();
        if(!opt.WallpaperPanelEnabled) WallpaperPanel.Close();
        PlayerPrefs.SetString(Pref,JsonConvert.SerializeObject(HeightOptions.Current));
        PlayerPrefs.Save();
    }
    internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, string color) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        rect.sizeDelta = new Vector2(w,h);
        rect.anchoredPosition = new Vector2(x,y);
        if (color != null) {
            Color tint;
            ColorUtility.TryParseHtmlString(color, out tint);
            rect.gameObject.AddComponent<Image>().color = tint;
        }
        return rect;
    }
    internal static TextMeshProUGUI Label(Transform parent, LocText sample, string text, float x, float y, float width, int size) {
        var rect = Box(parent,"Label",x,y,width,36,null);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = sample.font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }
    const float PanelHeight=500f;
    const float FooterY=-PanelHeight/2f+28f;
    const float ContentY=24f;
    static void PlaceButton(ConfirmDialogScreen dialog, Transform parent, string field, int column, float width) {
        var obj = (GameObject)AccessTools.Field(typeof(ConfirmDialogScreen),field).GetValue(dialog);
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent,false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        var buttonWidth = (width - 20f) / 3f;
        rect.sizeDelta = new Vector2(buttonWidth,40);
        rect.anchoredPosition = new Vector2(column * (buttonWidth + 10f),FooterY);
        var fitter = obj.GetComponent<ContentSizeFitter>();
        if (fitter) fitter.enabled = false;
    }
    static string ChoiceColor(bool selected) { return selected ? "#A44470" : "#20222C"; }
    static void Choice(Transform row,LocText sample,string text,float x,bool selected,System.Action action) {
        var box=Box(row,"Choice",x,0,128,36,ChoiceColor(selected));
        var button=box.gameObject.AddComponent<Button>();
        button.targetGraphic=box.GetComponent<Image>();
        var colors=button.colors;
        colors.normalColor=colors.disabledColor=colors.selectedColor=Color.white;
        button.colors=colors;
        button.interactable=!selected;
        Label(box,sample,text,0,0,126,15);
        button.onClick.AddListener(delegate {action();});
    }
    static void Pair(Transform parent,LocText sample,float y,string title,bool left,System.Action<bool> set,string first=null,string second=null) {
        var row=Box(parent,"Setting",0,y,440,46,"#3E4357");
        Label(row,sample,title,-143,0,150,16);
        Choice(row,sample,first ?? T("开启","On"),5,left,delegate {set(true);});
        Choice(row,sample,second ?? T("关闭","Off"),145,!left,delegate {set(false);});
    }
    static void Number(Transform panel,LocText sample,string title,float y,int min,int value,System.Action<int> update) {
        var row=Box(panel,"Height",0,y,440,54,"#3E4357");
        Label(row,sample,title,-143,0,150,16);
        var field=Box(row,"Value",173,0,74,36,"#202330");
        var viewport=Box(field,"Viewport",0,0,70,36,null);
        var text=Label(viewport,sample,"",0,0,70,17);
        field.gameObject.SetActive(false);
        var input=field.gameObject.AddComponent<TMP_InputField>();
        input.textViewport=viewport;
        input.textComponent=text;
        input.targetGraphic=field.GetComponent<Image>();
        input.contentType=TMP_InputField.ContentType.IntegerNumber;
        input.characterLimit=5;
        input.text=value.ToString();
        field.gameObject.SetActive(true);
        var control=Box(row,"Slider",31,0,190,42,"#00000000");
        Box(control,"Track",0,0,174,8,"#191C29");
        var fill=Box(Box(control,"Fill Area",0,0,174,8,null),"Fill",0,0,0,0,"#53C4CA");
        var handle=Box(Box(control,"Handle Area",0,0,174,30,null),"Handle",0,0,16,0,"#FAFAFA");
        var slider=control.gameObject.AddComponent<Slider>();
        slider.minValue=min;
        slider.maxValue=1024;
        slider.wholeNumbers=true;
        slider.fillRect=fill;
        slider.handleRect=handle;
        slider.targetGraphic=handle.GetComponent<Image>();
        slider.value=value;
        slider.onValueChanged.AddListener(delegate(float n) {
            update((int)n);
            input.text=((int)n).ToString();
        });
        input.onEndEdit.AddListener(delegate(string s) {
            int n;
            if(int.TryParse(s,out n)) slider.value=Mathf.Clamp(n,min,1024);
            input.text=((int)slider.value).ToString();
        });
    }
    static void Open(ModsScreen parent) {
        var old=HeightOptions.Current;
        var opt=old.Copy();
        var dialog=(ConfirmDialogScreen)KScreenManager.Instance.StartScreen(
            ScreenPrefabs.Instance.ConfirmDialogScreen.gameObject,parent.gameObject);
        var message=(LocText)AccessTools.Field(typeof(ConfirmDialogScreen),"popupMessage").GetValue(dialog);
        System.Action reset=null;
        dialog.PopupConfirmDialog(" ",delegate {Save(opt);},delegate {},
            T("恢复默认","Reset"),delegate {reset();},T("世界背景编辑器","World Background Editor"),T("保存","Save"),T("取消","Cancel"),null);
        dialog.deactivateOnConfigurableAction=false;
        var area=message.GetComponent<LayoutElement>();
        if(!area) area=message.gameObject.AddComponent<LayoutElement>();
        area.minHeight=area.preferredHeight=PanelHeight;
        Canvas.ForceUpdateCanvases();
        var panel=Box(message.transform,"WorldBackgroundEditor",0,0,440,PanelHeight,null);
        panel.localScale=Vector3.one * Mathf.Clamp(message.rectTransform.rect.width/440f,.75f,1f);
        RectTransform content=null;
        System.Action render=null;
        render=delegate {
            if(content) {content.gameObject.SetActive(false);Object.Destroy(content.gameObject);}
            content=Box(panel,"Settings",0,ContentY,440,440,null);
            Pair(content,message,195,T("自动拉平背景","Flatten new maps"),opt.FlattenEnabled,delegate(bool on){opt.FlattenEnabled=on;render();});
            Pair(content,message,144,T("建造与拆除背景","Paint & remove"),opt.EditEnabled,delegate(bool on){opt.EditEnabled=on;render();});
            Pair(content,message,93,T("局内背景窗口","Wallpaper panel"),opt.WallpaperPanelEnabled,delegate(bool on){opt.WallpaperPanelEnabled=on;render();});
            Label(content,message,T("Ctrl+F8 打开窗口，关闭此选项仍保留已选背景","Ctrl+F8 opens the panel. Disabling it keeps your image."),0,55,438,13);
            if(!opt.FlattenEnabled) {
                Label(content,message,T("新地图保留原有的太空分界线。","New maps keep their original space boundary."),0,-12,438,16);
                Label(content,message,T("已保存的高度设置会保留。","Saved height settings are retained."),0,-45,438,16);
                return;
            }
            bool auto=opt.Mode==HeightMode.Automatic;
            Pair(content,message,16,T("高度模式","Mode"),auto,delegate(bool on){
                opt.Mode=on?HeightMode.Automatic:HeightMode.Fixed;render();
            },T("自动加减","Automatic"),T("固定高度","Fixed"));
            if(auto) {
                Pair(content,message,-35,T("自动基准","Base"),opt.UsesBorder,delegate(bool on){
                    opt.Basis=on?AutoBase.Border:AutoBase.Area;render();
                },T("中子质边框","Neutronium"),T("太空面积","Space area"));
                Number(content,message,T("自动调整（格）","Offset (tiles)"),-90,-1024,opt.Offset,delegate(int n){opt.Offset=n;});
                Label(content,message,T("正数增加太空高度，分界线下移","Positive offsets lower the boundary."),0,-134,432,16);
                Label(content,message,T("负数减少太空高度，分界线上移","Negative offsets raise the boundary."),0,-160,432,16);
            } else {
                Number(content,message,T("固定高度（格）","Height (tiles)"),-39,1,opt.FixedHeight,delegate(int n){opt.FixedHeight=n;});
                Label(content,message,T("从地图顶部向下数，忽略自动调整值。","Count from the top. Offsets are ignored."),0,-94,432,16);
            }
            Label(content,message,T("自动拉平仅对新生成的地图生效。","Flattening only affects new maps."),0,-196,430,15);
        };
        reset=delegate {opt=new HeightOptions();render();};
        render();
        PlaceButton(dialog,panel,"configurableButton",-1,440);
        PlaceButton(dialog,panel,"cancelButton",0,440);
        PlaceButton(dialog,panel,"confirmButton",1,440);
    }
    [HarmonyPatch(typeof(ModsScreen),"BuildDisplay")]
    static class ModList {
        static readonly FieldInfo rows=AccessTools.Field(typeof(ModsScreen),"displayedMods");
        static bool warned;
        [HarmonyPriority(Priority.Last)]
        static void Postfix(ModsScreen __instance) {
            KButton pending=null;
            try {
                var entries=rows==null ? null : rows.GetValue(__instance) as System.Collections.IList;
                if (entries==null) throw new System.InvalidOperationException("Missing displayedMods");
                AddOptions(__instance,entries,ref pending);
            } catch (System.Exception ex) {
                if (pending) Object.Destroy(pending.gameObject);
                if (!warned) Debug.LogWarning("[WorldBackgroundEditor] Options button skipped: "+ex);
                warned=true;
            }
        }
        static void AddOptions(ModsScreen screen, System.Collections.IList entries, ref KButton pending) {
            var mods=Global.Instance.modManager.mods;
            foreach (object row in entries) {
                if (row==null) continue;
                var index=(int)AccessTools.Field(row.GetType(),"mod_index").GetValue(row);
                if (index<0 || index>=mods.Count || mods[index].staticID!="CSW.WorldBackgroundEditor") continue;
                var rect=(RectTransform)AccessTools.Field(row.GetType(),"rect_transform").GetValue(row);
                if (!rect) continue;
                var refs=rect.GetComponent<HierarchyReferences>();
                if (!refs) continue;
                var label=refs.GetReference<LocText>("Version");
                var source=refs.GetReference<KButton>("ManageButton");
                if (!label || !source) continue;
                var version=label.transform;
                if (!version.parent || version.parent.Find("WorldBackgroundEditorOptions")) return;
                var button=pending=Object.Instantiate(source,version.parent,false);
                button.name="WorldBackgroundEditorOptions";
                button.transform.SetSiblingIndex(version.GetSiblingIndex()+1);
                button.ClearOnClick();
                button.isInteractable=true;
                button.onClick+=delegate { Open(screen); };
                button.GetComponentInChildren<LocText>(true).text=T("选项","Options");
                var layout=button.GetComponent<UnityEngine.UI.LayoutElement>();
                if (!layout) layout=button.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                layout.minWidth=layout.preferredWidth=Chinese ? 60f : 90f;
                layout.flexibleWidth=0;
                button.gameObject.SetActive(true);
                pending=null;
                return;
            }
        }
    }
}
}
