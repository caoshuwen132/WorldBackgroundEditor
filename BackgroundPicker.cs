using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Zone=ProcGen.SubWorld.ZoneType;

namespace WorldBackgroundEditor {
 // Borrow the product sidebar and its search callbacks. Keep background choices
 // in their own instance of the native prefab, outside the building skin pool.
 static class BackgroundPicker {
    static readonly Zone[] zones={Zone.Sandstone,Zone.Forest,Zone.FrozenWastes,Zone.Ocean,Zone.Swamp,Zone.Rust,Zone.OilField,Zone.MagmaCore};
    static readonly SimHashes[] elements={SimHashes.SandStone,SimHashes.WoodLog,SimHashes.Ice,SimHashes.SaltWater,SimHashes.SlimeMold,SimHashes.Rust,SimHashes.CrudeOil,SimHashes.Magma};
    static readonly string[] zh={"砂岩","森林","冰原","海洋","沼泽","铁锈","油田","岩浆"};
    static readonly string[] en={"Sandstone","Forest","Frozen","Ocean","Swamp","Rust","Oil","Magma"};
    static ProductInfoScreen screen;
    static FacadeSelectionPanel picker;
    static readonly List<MultiToggle> choices=new List<MultiToggle>();
    static readonly Dictionary<GameObject,bool> visibility=new Dictionary<GameObject,bool>();
    static int selected;
    static bool leaving;
    internal static SearchUtil.NameSearchTermsCache SearchEntry(int i,bool chinese) {
        return new SearchUtil.NameSearchTermsCache {
            name=new SearchUtil.MatchCache {text=SearchUtil.Canonicalize(chinese?zh[i]:en[i])},
            searchTerms=new string[]{SearchUtil.Canonicalize(zh[i]),SearchUtil.Canonicalize(en[i])}
        };
    }
    internal static int Count {get{return zones.Length;}}
    internal static Zone ZoneAt(int n){return zones[n];}
    internal static string Name(int n) { return NativeOptions.T(zh[n],en[n]); }
    static string Id(int n) { return "WorldBackgroundEditor_"+zones[n]; }
    static T Field<T>(string name) {return (T)AccessTools.Field(typeof(FacadeSelectionPanel),name).GetValue(picker);}
    static void Show(GameObject obj,bool visible) {
        if(!obj) return;
        if(!visibility.ContainsKey(obj)) visibility.Add(obj,obj.activeSelf);
        obj.SetActive(visible);
    }
    // CollapseInfo is a pointer event handler. Bind its underlying bool method directly.
    internal static System.Action<ProductInfoScreen,bool> BindExpansion() {
        var method=AccessTools.Method(typeof(ProductInfoScreen),"ToggleExpandedInfo",new[]{typeof(bool)});
        if(method==null) return null;
        return (System.Action<ProductInfoScreen,bool>)System.Delegate.CreateDelegate(
            typeof(System.Action<ProductInfoScreen,bool>),method,false);
    }
    const string RemoveId="WorldBackgroundEditor_Space";
    internal static void Open(bool remove) {
        if(!HeightOptions.Current.EditEnabled) return;
        var target=remove ? RemoveId : Id(selected);
        if(picker) {
            if(picker.SelectedFacade==target) ApplyChoice();
            else picker.SelectedFacade=target;
            return;
        }
        var plan=PlanScreen.Instance;
        plan.SoftCloseRecipe();
        screen=plan.ProductInfoScreen;
        if(!screen) return;
        try {
            // Unity creates the native child panels in Awake on first activation.
            screen.Show(true);
            var original=screen.FacadeSelectionPanel;
            if(!original || !screen.materialSelectionPanel || !screen.facadeSelectionPanelPrefab)
                throw new System.InvalidOperationException("Native building panels are not initialized");
            var header=screen.titleBar ? screen.titleBar.GetComponentInChildren<KImage>() : null;
            if(header) header.ColorState=KImage.ColorSelector.Active;
            var expand=BindExpansion();
            if(expand!=null) expand(screen,false);
            Show(original.gameObject,false);
            Show(screen.materialSelectionPanel.gameObject,false);
            if(screen.sandboxInstantBuildToggle) Show(screen.sandboxInstantBuildToggle.gameObject,false);
            picker=Util.KInstantiateUI<FacadeSelectionPanel>(screen.facadeSelectionPanelPrefab.gameObject,screen.gameObject,false);
            picker.transform.SetSiblingIndex(original.transform.GetSiblingIndex());
            picker.gameObject.SetActive(true);
            var search=AccessTools.Field(typeof(ProductInfoScreen),"cosmeticSearchInputField").GetValue(screen) as KInputTextField;
            var bar=AccessTools.Field(typeof(FacadeSelectionPanel),"searchBarContainer").GetValue(original) as GameObject;
            Show(bar,true);
            Show(Field<GameObject>("searchBarContainer"),true);
            if(search) {
                for(var t=search.transform;t && t!=screen.transform;t=t.parent) {
                    if(!t.IsChildOf(screen.transform)) break;
                    Show(t.gameObject,true);
                }
                search.text="";
            }
            var more=Field<KButton>("getMoreButton");
            if(more) more.gameObject.SetActive(false);
            AccessTools.Field(typeof(FacadeSelectionPanel),"showGetMoreButton").SetValue(picker,false);
            for(int i=0;i<zones.Length;i++) Add(i);
            picker.OnFacadeSelectionChanged+=ApplyChoice;
            picker.SetSearchFilter("");
            picker.SelectedFacade=target;
        } catch(System.Exception e) {
            Debug.LogWarning("[WorldBackgroundEditor] Could not open background blueprints: "+e);
            Close();
        }
    }
    static void Add(int i) {
        var container=Field<RectTransform>("toggleContainer");
        var obj=Util.KInstantiateUI(Field<GameObject>("togglePrefab"),container.gameObject,true);
        var toggle=obj.GetComponent<MultiToggle>();
        var refs=obj.GetComponent<HierarchyReferences>();
        var mannequin=refs.GetReference<UIMannequin>("Mannequin");
        if(mannequin) mannequin.gameObject.SetActive(false);
        var banner=refs.GetReference<Image>("DlcBanner");
        if(banner) banner.gameObject.SetActive(false);
        var image=refs.GetReference<Image>("FGImage");
        var icon=Def.GetUISprite(ElementLoader.FindElementByHash(elements[i]));
        if(icon!=null && icon.first) {image.sprite=icon.first; image.color=icon.second;}
        image.SetAlpha(1f);
        obj.GetComponent<ToolTip>().SetSimpleTooltip(Name(i));
        var id=Id(i);
        // Native FacadeToggle constructors require a cosmetics database permit.
        // Populate the three fields of the UI record without registering a permit.
        var active=Field<IDictionary>("activeFacadeToggles");
        var type=active.GetType().GetGenericArguments()[1];
        var entry=System.Activator.CreateInstance(type);
        AccessTools.Property(type,"id").SetValue(entry,id,null);
        AccessTools.Property(type,"gameObject").SetValue(entry,obj,null);
        AccessTools.Property(type,"multiToggle").SetValue(entry,toggle,null);
        active.Add(id,entry);
        Field<IDictionary>("searchCaches").Add(id,SearchEntry(i,Name(i)==zh[i]));
        toggle.onClick=delegate { if(picker) picker.SelectedFacade=id; };
        choices.Add(toggle);
    }
    static void ApplyChoice() {
        if(picker.SelectedFacade==RemoveId) {
            screen.titleBar.SetTitle(NativeOptions.T("拆除背景","Remove background"));
            BackgroundTool.Begin(Zone.Space);
            return;
        }
        for(int i=0;i<choices.Count;i++) if(picker.SelectedFacade==Id(i)) {
            selected=i;
            screen.titleBar.SetTitle(NativeOptions.T("建造背景","Paint background")+" · "+Name(i));
            BackgroundTool.Begin(zones[i]);
            return;
        }
    }
    internal static void Close() {
        if(!screen) {picker=null;choices.Clear();visibility.Clear();return;}
        var owner=screen;
        screen=null;
        if(picker) {
            picker.OnFacadeSelectionChanged-=ApplyChoice;
            picker.gameObject.SetActive(false);
            Object.Destroy(picker.gameObject);
        }
        picker=null;
        choices.Clear();
        foreach(var pair in visibility) if(pair.Key) pair.Key.SetActive(pair.Value);
        visibility.Clear();
        owner.Show(false);
        StopBrush();
    }
    static void StopBrush() {
        var pc=PlayerController.Instance;
        if(pc && pc.ActiveTool is BackgroundTool) {
            leaving=true;
            try {pc.ToolDeactivated(pc.ActiveTool);} finally {leaving=false;}
        }
    }
    [HarmonyPatch(typeof(FacadeSelectionPanel),"RefreshTogglesForBuilding")]
    static class Refresh {
        static bool Prefix(FacadeSelectionPanel __instance) {
            if(!picker || __instance!=picker) return true;
            for(int i=0;i<choices.Count;i++) choices[i].ChangeState(picker.SelectedFacade==Id(i)?1:0);
            return false;
        }
    }
    // Leave the native facade reference untouched even if opening fails.
    [HarmonyPatch(typeof(ProductInfoScreen),"SetFacadeSearchFilter")]
    static class Search {
        static bool Prefix(ProductInfoScreen __instance,string __0) {
            if(!picker || __instance!=screen) return true;
            picker.SetSearchFilter(__0 ?? "");
            return false;
        }
    }
    [HarmonyPatch(typeof(PlanScreen),"OnActiveToolChanged")]
    static class ToolChanged {
        static bool Prefix(object __0) {return !leaving && !(__0 is BackgroundTool);}
    }
    [HarmonyPatch(typeof(PlanScreen),"CloseCategoryPanel")]
    static class CloseBase { static void Prefix(){if(picker) Close();} }
    [HarmonyPatch(typeof(PlanScreen),"CloseRecipe")]
    static class CloseRecipe { static void Prefix(){if(picker) Close();} }
    [HarmonyPatch(typeof(PlanScreen),"OnSelectBuilding")]
    static class Building { static void Prefix(){if(picker) Close();} }
 }
}
