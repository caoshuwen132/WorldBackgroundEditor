using System;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;

namespace WorldBackgroundEditor {
 internal static class ImagePicker {
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [StructLayout(LayoutKind.Sequential)]
    struct OpenFile {
        public int size;
        public IntPtr owner,instance,filter,custom;
        public int customSize,filterIndex;
        public IntPtr file;
        public int capacity;
        public IntPtr fileTitle;
        public int titleCapacity;
        public IntPtr initial,title;
        public int flags;
        public ushort offset,extension;
        public IntPtr defaultExt,data,hook,template,reserved;
        public int reservedSize,flagsEx;
    }
    [DllImport("comdlg32.dll",ExactSpelling=true)] static extern bool GetOpenFileNameW(ref OpenFile info);
    [DllImport("comdlg32.dll")] static extern int CommDlgExtendedError();
    internal static string File(string folder){
        var info=new OpenFile{size=Marshal.SizeOf(typeof(OpenFile)),owner=GetActiveWindow(),
            capacity=32768,filterIndex=1,flags=0x80000|0x1000|0x800|8|4};
        try {
            info.file=Marshal.AllocHGlobal(info.capacity*2);
            Marshal.WriteInt16(info.file,0);
            info.filter=Marshal.StringToHGlobalUni("PNG / JPEG\0*.png;*.jpg;*.jpeg\0\0");
            info.initial=Marshal.StringToHGlobalUni(folder);
            info.title=Marshal.StringToHGlobalUni(NativeOptions.T("更换图片","Choose image"));
            if(GetOpenFileNameW(ref info)) return Marshal.PtrToStringUni(info.file);
            int code=CommDlgExtendedError();
            if(code!=0) throw new IOException("Open image dialog: "+code);
            return null;
        } finally {
            Marshal.FreeHGlobal(info.file);Marshal.FreeHGlobal(info.filter);
            Marshal.FreeHGlobal(info.initial);Marshal.FreeHGlobal(info.title);
        }
    }
    delegate int Callback(IntPtr hwnd,int message,IntPtr item,IntPtr data);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Browse {
        public IntPtr owner,root,display;
        public string title;
        public int flags;
        public Callback callback;
        public IntPtr data;
        public int image;
    }
    [DllImport("shell32.dll",ExactSpelling=true)] static extern IntPtr SHBrowseForFolderW(ref Browse info);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern bool SHGetPathFromIDListW(IntPtr item,StringBuilder path);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr SendMessageW(IntPtr hwnd,int msg,IntPtr w,string path);
    internal static string Directory(string folder){
        var info=new Browse{owner=GetActiveWindow(),title=NativeOptions.T("更换图片目录","Choose image folder"),flags=1|16};
        info.callback=delegate(IntPtr hwnd,int msg,IntPtr item,IntPtr data){
            if(msg==1) SendMessageW(hwnd,0x467,new IntPtr(1),folder);
            return 0;
        };
        IntPtr pidl=SHBrowseForFolderW(ref info);
        if(pidl==IntPtr.Zero) return null;
        try {
            var path=new StringBuilder(260);
            if(!SHGetPathFromIDListW(pidl,path)) throw new IOException("Invalid folder");
            return path.ToString();
        } finally {Marshal.FreeCoTaskMem(pidl);}
    }
 }
}