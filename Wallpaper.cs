using System;
using System.IO;
using System.Reflection.Emit;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using HarmonyLib;
using Newtonsoft.Json;
using Obj=UnityEngine.Object;

namespace WorldBackgroundEditor {
 public sealed class ImageSettings {
    public string File="sample/Rings.png";
    public string ImageDirectory;
    public bool Enabled, Map, CoverPodVista, CoverPlanet, HideBiomes;
    internal const int Sand=0x433523;
    public int BiomePreset=-1;
    internal bool Solid {get{return HideBiomes && BiomePreset<0;}}
    public int[] TintStrengths={48,48,48,48,48,48,48,48};
    internal int Strength {
        get{return BiomePreset<0?48:TintStrengths[BiomePreset];}
        set{if(BiomePreset>=0) TintStrengths[BiomePreset]=Math.Max(0,Math.Min(100,value));}
    }
    internal bool Tinted {get{return HideBiomes && BiomePreset>=0 && StoredColor>=0 && Strength>0;}}
    // Native tint belongs to the back-wall texture, never the rectangular wallpaper mask.
    public int BaseRGB=Sand;
    public int[] BiomeTints={-1,-1,-1,-1,-1,-1,-1,-1};
    internal int StoredColor {
        get{return BiomePreset<0?BaseRGB:BiomeTints[BiomePreset];}
        set{if(BiomePreset<0) BaseRGB=value;else BiomeTints[BiomePreset]=value;}
    }
    internal int CurrentRGB {
        get{return StoredColor<0?BiomeBackdrop.OriginalRGB(BiomePreset):StoredColor;}
    }
    internal void SetChannel(int shift,int value){
        StoredColor=(CurrentRGB & ~(255<<shift)) | (Math.Max(0,Math.Min(255,value))<<shift);
    }
    internal Color BaseColor(){
        int rgb=CurrentRGB;
        return new Color((rgb>>16&255)/255f,(rgb>>8&255)/255f,(rgb&255)/255f,1);
    }
    public int Zoom=100, X, Y, Opacity=100;
    internal ImageSettings Snapshot(){
        var copy=(ImageSettings)MemberwiseClone();
        copy.BiomeTints=(int[])BiomeTints.Clone();
        copy.TintStrengths=(int[])TintStrengths.Clone();
        return copy;
    }
    public void Reset() {Zoom=100; X=Y=0; Opacity=100;}
    public void Clamp() {
        if(TintStrengths==null || TintStrengths.Length!=BackgroundPicker.Count){
            var old=TintStrengths;
            TintStrengths=new int[BackgroundPicker.Count];
            for(int i=0;i<TintStrengths.Length;i++) TintStrengths[i]=old!=null && i<old.Length?old[i]:48;
        }
        for(int i=0;i<TintStrengths.Length;i++) TintStrengths[i]=Math.Max(0,Math.Min(100,TintStrengths[i]));
        if(BiomeTints==null || BiomeTints.Length!=BackgroundPicker.Count){
            int[] old=BiomeTints;
            BiomeTints=new int[BackgroundPicker.Count];
            for(int i=0;i<BiomeTints.Length;i++) BiomeTints[i]=old!=null && i<old.Length?old[i]:-1;
        }
        for(int i=0;i<BiomeTints.Length;i++) if(BiomeTints[i]<0 || BiomeTints[i]>0xffffff) BiomeTints[i]=-1;
        if(BiomePreset<0 || BiomePreset>=BackgroundPicker.Count) BiomePreset=-1;
        if(BaseRGB<0 || BaseRGB>0xffffff) BaseRGB=Sand;
        Zoom=Math.Max(10,Math.Min(400,Zoom));
        X=Math.Max(-100,Math.Min(100,X)); Y=Math.Max(-100,Math.Min(100,Y));
        Opacity=Math.Max(0,Math.Min(100,Opacity));
    }
    // X/Y are percentages of the reference frame. Cover the viewport by default.
    public Rect Placement(Rect frame,int width,int height) {
        float scale=Math.Max(frame.width/width,frame.height/height)*Zoom/100f;
        float w=width*scale,h=height*scale;
        return new Rect(frame.x+(frame.width-w)*.5f+frame.width*X/100f,
            frame.y+(frame.height-h)*.5f+frame.height*Y/100f,w,h);
    }
 }
 internal static class Wallpaper {
    const string Key="CSW.WorldBackgroundEditor.Wallpaper";
    internal static string Root;
    internal static string Legacy {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Klei","OxygenNotIncluded","WorldBackgroundEditor","Images");}}
    internal static string DefaultFolder {get{return Path.Combine(Root,"Backgrounds");}}
    internal static string Id(string path){
        string id="sample/"+Path.GetFileName(path);
        return String.Equals(path,Resolve(id),StringComparison.OrdinalIgnoreCase)
            ? id : path;
    }
    internal static string Resolve(string id){
        if(String.IsNullOrEmpty(id)) return "";
        if(id.StartsWith("sample/")){
            string name=Path.GetFileName(id);
            string dir=(id==Space.First || id==Space.Second)?"Space":
                (id==Ground.First || id==Ground.Second)?"Underground":"";
            return Path.Combine(DefaultFolder,dir,name);
        }
        if(id.StartsWith("user/")) return Path.Combine(Legacy,Path.GetFileName(id));
        return id;
    }
    internal static readonly Layer Space=new Layer(Key,"Rings","Aurora");
    internal static readonly Layer Ground=new Layer(Key+".Ground","Grotto","Crystal");
    static ImageSettings Options {get{return Space.Options;}}
    static Texture2D Image {get{return Space.Image;}}
    internal static void Save(){Space.Save();Ground.Save();PlayerPrefs.Save();}
    internal sealed class Layer {
    readonly string key;
    internal string DefaultPath {get{return Path.GetDirectoryName(Resolve(First));}}
    internal string Folder {
        get{return Directory.Exists(Options.ImageDirectory)?Options.ImageDirectory:DefaultPath;}
        set{Options.ImageDirectory=String.Equals(value,DefaultPath,StringComparison.OrdinalIgnoreCase)?"":value;}
    }
    internal readonly string First,Second;
    internal readonly int DefaultOpacity;
    internal void ResetLayout(){Options.Reset();Options.Opacity=DefaultOpacity;}
    internal Layer(string pref,string first,string second){
        key=pref;First="sample/"+first+".png";Second="sample/"+second+".png";
        DefaultOpacity=pref==Key?100:25;
        Options=Defaults();
    }
    internal ImageSettings Defaults(){
        var settings=new ImageSettings{File=First,Enabled=true,Opacity=DefaultOpacity};
        if(key==Key+".Ground"){
            settings.HideBiomes=true;
            settings.BiomePreset=1; // Forest, using its native tint.
        }
        return settings;
    }
    internal void Clear(){
        Cancel();
        if(Image) Obj.Destroy(Image);
        Image=null;loaded=false;Error="";cachedDir=null;Files.Clear();imageId=null;
    }
    internal ImageSettings Options;
    internal readonly List<string> Files=new List<string>();
    internal Texture2D Image;
    internal string Error="";
    bool loaded;
    string cachedDir,imageId;
    System.DateTime dirStamp,imageStamp;
    UnityWebRequest pending;
    System.DateTime pendingStamp;
    bool recovering,pendingOpaque;
    internal bool Opaque;
    string queued,requested;
    float nextRead;
    ImageSettings deferred;
    internal string Selection {get{return queued??requested??Options.File;}}
    internal bool Selected {get{return queued!=null || requested!=null || Options.Enabled;}}
    internal bool Supported(string file) {
        string ext=Path.GetExtension(file).ToLowerInvariant();
        return ext==".jpg" || ext==".jpeg" || ext==".png";
    }
    internal void Scan() {
        try {
            var dir=Folder;
            var stamp=Directory.GetLastWriteTimeUtc(dir);
            if(dir==cachedDir && stamp==dirStamp) return;
            var paths=Directory.GetFiles(dir);
            Array.Sort(paths,StringComparer.OrdinalIgnoreCase);
            Files.Clear();
            foreach(var p in paths) if(Supported(p)) Files.Add(Id(p));
            cachedDir=dir;dirStamp=stamp;
        } catch(Exception ex) {Files.Clear();cachedDir=null;Fail(ex);}
    }
    internal void CheckFile(){
        if(!Options.Enabled || pending!=null || queued!=null) return;
        string path=Resolve(Options.File);
        if(!File.Exists(path) || File.GetLastWriteTimeUtc(path)!=imageStamp) Select(Options.File);
    }
    internal void Fail(Exception ex) {
        Error=NativeOptions.T("无法读取，请检查图片或目录","Check image or folder");
        Debug.LogWarning("[WorldBackgroundEditor] Wallpaper: "+ex.Message);
    }
    internal void Save() {
        // Persist the last verified image now. Commit a pending selection only after decoding.
        deferred=queued!=null || requested!=null?Options.Snapshot():null;
        PlayerPrefs.SetString(key,JsonConvert.SerializeObject(Options));
    }
    internal void Init() {
        if(loaded) return;
        loaded=true;
        try {
            Options=JsonConvert.DeserializeObject<ImageSettings>(PlayerPrefs.GetString(key,"")) ?? Defaults();
            Options.Clamp();
            if(String.IsNullOrEmpty(Options.File)) Options.File=First;
            if(Options.ImageDirectory==null){
                // Migrate a former shared custom directory only for external images.
                string old=PlayerPrefs.GetString(Key+".Folder","");
                Folder=Path.IsPathRooted(Options.File) && Directory.Exists(old)
                    && !String.Equals(old,DefaultFolder,StringComparison.OrdinalIgnoreCase)?old:DefaultPath;
            }
            if(Options.Enabled) Select(Options.File);
        } catch(Exception ex) {Fail(ex); Options.Enabled=false;}
    }
    internal void Cancel(){
        queued=null;requested=null;deferred=null;
        ReleaseRequest();
    }
    void ReleaseRequest(){
        if(pending==null) return;
        var old=pending;pending=null;
        try{
            if(!old.isDone) old.Abort();
            else if(old.result==UnityWebRequest.Result.Success){
                var unused=DownloadHandlerTexture.GetContent(old);
                if(unused) Obj.Destroy(unused);
            }
        } catch(Exception ex){Debug.LogWarning("[WorldBackgroundEditor] Cancelling image: "+ex.Message);}
        finally {old.Dispose();}
    }
    internal void Original(){
        Cancel();Options.Enabled=false;Error="";
        if(Image) Obj.Destroy(Image);
        Image=null;imageId=null;
    }
    internal void Queue(string id){
        Cancel();Error="";recovering=false;
        queued=id;nextRead=Time.realtimeSinceStartup+.075f;
    }
    internal void Select(string id){
        if(id!=null && id==requested) return;
        Cancel();recovering=false;Error="";
        Begin(id);
    }
    void Begin(string id){
        try {
            string path=Resolve(id);
            if(!Path.IsPathRooted(path) || !Supported(path)) throw new InvalidDataException("Invalid image path");
            var info=new FileInfo(path);
            if(!info.Exists) throw new FileNotFoundException("Missing wallpaper");
            if(info.Length>32*1024*1024) throw new InvalidDataException("Image exceeds 32 MiB");
            pendingStamp=info.LastWriteTimeUtc;
            if(Image && imageId==id && pendingStamp==imageStamp){
                Commit(id);return;
            }
            if(!CheckHeader(path,SystemInfo.maxTextureSize)) throw new InvalidDataException("Expected PNG/JPEG up to 8192px and 24 megapixels");
            // Only file URIs created from local paths. Unity decodes on a worker.
            var uri=new Uri(info.FullName);
            if(!uri.IsFile) throw new InvalidDataException("Local files only");
            pendingOpaque=OpaqueSource(path);
            pending=UnityWebRequestTexture.GetTexture(uri.AbsoluteUri,true);
            pending.SendWebRequest();
            requested=id;
        } catch(Exception ex){ReleaseRequest();Recover(id,ex);}
    }
    internal string Fallback(string failed){return failed==First?Second:First;}
    void Commit(string id){
        Options.File=id;Options.Enabled=true;requested=null;
        if(deferred==null) return;
        deferred.File=id;deferred.Enabled=true;
        var saved=deferred;deferred=null;
        try{PlayerPrefs.SetString(key,JsonConvert.SerializeObject(saved));PlayerPrefs.Save();}
        catch(Exception ex){Debug.LogWarning("[WorldBackgroundEditor] Could not save image choice: "+ex.Message);}
    }
    void Recover(string failed,Exception ex){
        requested=null;Fail(ex);
        if(!recovering){
            recovering=true;
            string fallback=Fallback(failed);
            Error=NativeOptions.T("图片失效，改用内置范例","Image unavailable. Using sample.");
            Begin(fallback);
        } else if(Image && imageId!=null){
            Commit(imageId);
        } else {Options.Enabled=false;deferred=null;}
    }
    internal bool Pump(){
        if(queued!=null && Time.realtimeSinceStartup>=nextRead){
            string id=queued;queued=null;Begin(id);
            if(pending==null || recovering) return true;
        }
        if(pending==null || !pending.isDone) return false;
        var done=pending;pending=null;
        Texture2D next=null;
        try {
            if(done.result!=UnityWebRequest.Result.Success) throw new InvalidDataException(done.error);
            next=DownloadHandlerTexture.GetContent(done);
            if(!next || !Allowed(next.width,next.height)) throw new InvalidDataException("Invalid texture");
            next.wrapMode=TextureWrapMode.Clamp;
            next.filterMode=FilterMode.Bilinear;
            if(Image) Obj.Destroy(Image);
            Image=next;Opaque=pendingOpaque;imageId=requested;imageStamp=pendingStamp;
            next=null;
            Commit(imageId);
            return false;
        } catch(Exception ex){
            if(next) Obj.Destroy(next);
            Recover(requested,ex);
            return true;
        } finally {done.Dispose();}
    }
    }
    static Mesh mesh, skyPlane;
    static Rect sky,lastSky,lastFrame;
    static int lastOpacity;
    // TerrainBG overrides Mesh.bounds for culling. Use the actual star vertices.
    internal static Rect SkyRect(Vector3[] points) {
        var box=new Bounds(points[0],Vector3.zero);
        foreach(var point in points) box.Encapsulate(point);
        return Rect.MinMaxRect(box.min.x,box.min.y,box.max.x,box.max.y);
    }
    static Material mat;
    static readonly Vector3[] verts=new Vector3[4];
    static readonly Vector2[] uv=new Vector2[4];
    static readonly Color[] tint=new Color[4];
    static readonly int[] triangles={0,1,2,0,2,3};
    static bool Allowed(int w,int h){
        return w>0 && h>0 && w<=8192 && h<=8192 && w*h<=24000000;
    }
    static int U16(Stream input){
        int a=input.ReadByte(),b=input.ReadByte();
        return b<0?-1:(a<<8)|b;
    }
    // RGB PNG can still declare a transparent colour via tRNS. Unknown formats
    // stay on the geometry path, which preserves source alpha exactly.
    internal static bool OpaqueSource(string path){
        using(var f=File.OpenRead(path)){
            int sig=U16(f);
            if(sig==0xffd8) return true;
            if(sig!=0x8950 || f.Length<33) return false;
            f.Position=25;
            int type=f.ReadByte();
            if(type!=0 && type!=2) return false;
            f.Position=33;
            while(f.Position+12<=f.Length){
                long len=((long)U16(f)<<16)+U16(f);
                int chunk=(U16(f)<<16)+U16(f);
                if(len>f.Length-f.Position-4 || chunk==0x74524e53) return false;
                if(chunk==0x49444154) return true;
                f.Position+=len+4;
            }
            return false;
        }
    }
    static bool ValidHeader(string path){return CheckHeader(path,8192);}
    static bool CheckHeader(string path,int limit){
        using(var input=File.OpenRead(path)) return Dimensions(input,limit);
    }
    internal static bool ValidSize(byte[] b){
        if(b==null) return false;
        using(var input=new MemoryStream(b,false)) return Dimensions(input,8192);
    }
    static bool Dimensions(Stream input,int limit){
        if(input.Length<24) return false;
        int sig=U16(input);
        if(sig==0x8950 && U16(input)==0x4e47){
            input.Position=16;
            if(U16(input)!=0) return false;
            int width=U16(input);
            if(U16(input)!=0) return false;
            int height=U16(input);
            return width<=limit && height<=limit && Allowed(width,height);
        }
        if(sig!=0xffd8) return false;
        while(input.Position+4<=input.Length && input.ReadByte()==255){
            int code;
            do{code=input.ReadByte();}while(code==255);
            int len=U16(input);
            if(len<2 || input.Position+len-2>input.Length) return false;
            if(code>=192 && code<=194){
                if(len<8) return false;
                input.ReadByte();
                int height=U16(input);
                int width=U16(input);
                return width<=limit && height<=limit && Allowed(width,height);
            }
            input.Position+=len-2;
        }
        return false;
    }
    static bool Draw(Mesh original,Vector3 position,Quaternion rotation,Material source,int layer) {
        if(!Options.Enabled || !Image || !CameraController.Instance || !ClusterManager.Instance) return false;
        var world=ClusterManager.Instance.activeWorld;
        var cam=CameraController.Instance.baseCamera;
        if(!world || world.IsModuleInterior || !cam || !cam.enabled || Options.Opacity==0) return false;
        if(!original) return false;
        if(skyPlane!=original) {
            sky=SkyRect(original.vertices);
            skyPlane=original;
        }
        var p=cam.transform.position;
        float half=cam.orthographicSize;
        var frame=Options.Map ? sky : new Rect(p.x-half*cam.aspect,p.y-half,2*half*cam.aspect,2*half);
        var r=Options.Placement(frame,Image.width,Image.height);
        float x=Math.Max(sky.xMin,r.xMin), y=Math.Max(sky.yMin,r.yMin);
        float a=Math.Min(sky.xMax,r.xMax), b=Math.Min(sky.yMax,r.yMax);
        if(a<=x || b<=y) return false;
        if(!mat) {
            var shader=Shader.Find("Sprites/Default");
            if(!shader) throw new InvalidOperationException("Missing sprite shader");
            mat=new Material(shader);
            Debug.Log("[WorldBackgroundEditor] Replacing star draw: "+source.shader.name+" queue="+source.renderQueue);
        }
        if(!mesh) {hasTriangles=false;mesh=new Mesh();mesh.name="World Background Editor";mesh.MarkDynamic();}
        if(mat.mainTexture!=Image) mat.mainTexture=Image;
        if(mat.renderQueue!=source.renderQueue) mat.renderQueue=source.renderQueue;
        if(!hasTriangles || lastFrame!=r || lastSky!=sky || lastOpacity!=Options.Opacity){
            float z=0f;
            verts[0]=new Vector3(x,y,z);verts[1]=new Vector3(x,b,z);
            verts[2]=new Vector3(a,b,z);verts[3]=new Vector3(a,y,z);
            for(int i=0;i<4;i++) {
                uv[i]=new Vector2((verts[i].x-r.x)/r.width,(verts[i].y-r.y)/r.height);
                tint[i]=new Color(1,1,1,Options.Opacity*.01f);
            }
            mesh.vertices=verts;mesh.uv=uv;mesh.colors=tint;
            if(!hasTriangles) {mesh.triangles=triangles;hasTriangles=true;}
            mesh.RecalculateBounds();
            lastSky=sky;lastFrame=r;lastOpacity=Options.Opacity;
        }
        if(Options.Opacity<100) {
            Graphics.DrawMesh(original,position,rotation,source,layer);
            position.z-=.001f;
        }
        Graphics.DrawMesh(mesh,position,rotation,mat,layer);
        return true;
    }
    static bool hasTriangles;
    [HarmonyPatch(typeof(TerrainBG),"LateUpdate")]
    static class Render {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
            var field=AccessTools.Field(typeof(TerrainBG),"starsPlane");
            var draw=AccessTools.Method(typeof(Graphics),"DrawMesh",new[]{typeof(Mesh),typeof(Vector3),typeof(Quaternion),typeof(Material),typeof(int)});
            var replacement=AccessTools.Method(typeof(Render),"DrawStars");
            var code=new List<CodeInstruction>(instructions);
            // Only the star submission. Leave planets, terrain and other meshes untouched.
            for(int i=0;i+6<code.Count;i++) {
                if(field!=null && draw!=null && code[i].LoadsField(field) && code[i+6].Calls(draw)) {
                    code[i+6].operand=replacement;
                    return code;
                }
            }
            Debug.LogWarning("[WorldBackgroundEditor] Star draw not found; using original sky.");
            return code;
        }
        static void DrawStars(Mesh original,Vector3 position,Quaternion rotation,Material source,int layer) {
            try {if(Draw(original,position,rotation,source,layer)) return;}
            catch(Exception ex){Options.Enabled=false;Space.Fail(ex);}
            Graphics.DrawMesh(original,position,rotation,source,layer);
        }
    }
    // Keep the planet's motion, event timing and other LateUpdate work intact.
    [HarmonyPatch(typeof(ParallaxBackgroundObject),"LateUpdate")]
    static class Planet {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
            var draw=AccessTools.Method(typeof(Graphics),"DrawMesh",new[]{typeof(Mesh),typeof(Matrix4x4),typeof(Material),typeof(int)});
            var code=new List<CodeInstruction>(instructions);
            var call=code.FindLast(op=>draw!=null && op.Calls(draw));
            if(call!=null) call.operand=AccessTools.Method(typeof(Planet),"DrawPlanet");
            else Debug.LogWarning("[WorldBackgroundEditor] Planet draw not found; keeping original planet.");
            return code;
        }
        static void DrawPlanet(Mesh planet,Matrix4x4 matrix,Material source,int layer) {
            if(Options.CoverPlanet && Options.Enabled && Image && ClusterManager.Instance){
                var world=ClusterManager.Instance.activeWorld;
                if(world && !world.IsModuleInterior) return;
            }
            Graphics.DrawMesh(planet,matrix,source,layer);
        }
    }
    [HarmonyPatch(typeof(OrbitalObject),"RenderEveryTick")]
    static class OrbitPlanet {
        static bool logged;
        // Filter the boolean at both uses, so the native activeSelf comparison
        // and SetActive always agree. The game still updates position and scale.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
            var code=new List<CodeInstruction>(instructions);
            var active=AccessTools.PropertyGetter(typeof(GameObject),"activeSelf");
            var set=AccessTools.Method(typeof(GameObject),"SetActive",new[]{typeof(bool)});
            var data=AccessTools.Field(typeof(OrbitalObject),"orbitData");
            var filter=AccessTools.Method(typeof(OrbitPlanet),"Visible");
            if(data==null || active==null || set==null || data.FieldType!=typeof(OrbitalData)){
                Debug.LogWarning("[WorldBackgroundEditor] Keeping native orbital visibility");
                return code;
            }
            for(int i=0;i+5<code.Count;i++){
                if(!code[i].Calls(active) || !code[i+1].IsLdloc()) continue;
                int j=code.FindIndex(i+2,c=>c.Calls(set));
                if(j<0 || !code[j-1].IsLdloc() || code[j-1].LocalIndex()!=code[i+1].LocalIndex()) continue;
                foreach(int pos in new[]{j,i+2}) code.InsertRange(pos,new[]{
                    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,data),
                    new CodeInstruction(OpCodes.Call,filter)});
                return code;
            }
            Debug.LogWarning("[WorldBackgroundEditor] Orbital visibility hook unavailable");
            return code;
        }
        static bool Visible(bool original,OrbitalData data){
            if(!original || data==null || data.orbitalType!=OrbitalData.OrbitalType.world) return original;
            if(!Options.CoverPlanet || !Options.Enabled || !Image || !ClusterManager.Instance) return true;
            var world=ClusterManager.Instance.activeWorld;
            if(!world || world.IsModuleInterior) return true;
            if(!logged){
                Debug.Log("[WorldBackgroundEditor] Hiding orbital planet "+data.Id);
                logged=true;
            }
            return false;
        }
    }
    [HarmonyPatch(typeof(Game),"LateUpdate")]
    static class Controls {
        static bool Tick(Layer layer){
            try{return layer.Pump();}
            catch(Exception ex){layer.Cancel();layer.Fail(ex);return true;}
        }
        static void Postfix() {
            Space.Init();Ground.Init();
            if(Tick(Space) | Tick(Ground)){
                try{WallpaperPanel.RefreshIfOpen();}
                catch(Exception ex){Debug.LogWarning("[WorldBackgroundEditor] Panel refresh: "+ex.Message);WallpaperPanel.Close();}
            }
            if(HeightOptions.Current.WallpaperPanelEnabled && Application.isFocused && Input.GetKeyDown(KeyCode.F8)
                && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))) {
                try {WallpaperPanel.Toggle();}catch(Exception ex){Space.Fail(ex);WallpaperPanel.Close();}
            }
        }
    }
    [HarmonyPatch(typeof(Game),"OnCleanUp")]
    static class Cleanup {
        static void Prefix() {
            WallpaperPanel.Close();
            if(mesh) Obj.Destroy(mesh);
            if(mat) Obj.Destroy(mat);
            Space.Clear();Ground.Clear();Underground.Clear();
            skyPlane=null;mesh=null;mat=null;hasTriangles=false;
        }
    }
 }
}
