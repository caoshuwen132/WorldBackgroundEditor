$ErrorActionPreference='Stop'
if(!('MaskProbe' -as [type])){
 Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class MaskProbe {
 [DllImport("d3dcompiler_47.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
 static extern int D3DCompile(byte[] src,UIntPtr size,string name,IntPtr defines,IntPtr includes,string entry,string target,uint flags,uint flags2,out IntPtr code,out IntPtr err);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetBuffer(IntPtr self);
 static IntPtr Call(IntPtr obj,int index){
    var fn=Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size);
    return ((GetBuffer)Marshal.GetDelegateForFunctionPointer(fn,typeof(GetBuffer)))(obj);
 }
 public static long Compile(byte[] src){
    IntPtr blob,err;
    int hr=D3DCompile(src,(UIntPtr)src.Length,"BackgroundMask.hlsl",IntPtr.Zero,IntPtr.Zero,"Main","ps_5_0",1u<<18,0,out blob,out err);
    try {
        if(hr<0) throw new Exception(err==IntPtr.Zero?hr.ToString():Marshal.PtrToStringAnsi(Call(err,3)));
        return Call(blob,4).ToInt64();
    }finally{
        if(blob!=IntPtr.Zero) Marshal.Release(blob);
        if(err!=IntPtr.Zero) Marshal.Release(err);
    }
 }
}
"@
}
$size=[MaskProbe]::Compile([IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'BackgroundMask.hlsl')))
"ps_5_0 compilation passed ($size bytes)"