$ErrorActionPreference = 'Stop'
$m=if ($env:ONI_MANAGED) { $env:ONI_MANAGED } else { 'E:\SteamLibrary\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed' }
Set-Location $PSScriptRoot
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /nostdlib /noconfig "/reference:$m\mscorlib.dll" "/reference:$m\netstandard.dll" "/reference:$m\System.dll" "/reference:$m\System.Core.dll" "/reference:$m\Assembly-CSharp.dll" "/reference:$m\UnityEngine.CoreModule.dll"  "/reference:$m\UnityEngine.UIModule.dll" "/reference:$m\Newtonsoft.Json.dll" "/reference:$m\Unity.TextMeshPro.dll" "/reference:$m\UnityEngine.UI.dll" /codepage:65001 /target:library /optimize+ /out:WorldBackgroundEditor\WorldBackgroundEditor.dll "/reference:$m\0Harmony.dll" "/reference:$m\Assembly-CSharp-firstpass.dll" WorldBackgroundEditor.cs NativeOptions.cs BackgroundTools.cs BackgroundPicker.cs
if ($LASTEXITCODE) { throw 'Build failed' }
