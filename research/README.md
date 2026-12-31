# 地下背景 GPU 蒙版可行性

本机运行日志显示 Unity 6000.3.17f1、Direct3D 11 和 RTX 4060 Laptop。游戏资源中可见 Klei/Sprite2DMask、Klei/BackWallArray、UI/Default 等名称，未确认这些内置材质能组合三张独立纹理。v1.13.0 使用几何蒙版。v1.14.0 接入了下述独立模板缓冲方案，继续保留几何实现。

## v1.14.0 游戏内路径

GpuMask.cs 使用游戏随附的 UI/Default 模板写入、清除、相等测试三个通道。先按世界格写入模板，再用打印舱二值轮廓挖空，最后绘制图片与上沿渐变。输出由 Sprites/Default 在原来的地下层绘制。所有模板操作仅发生在独立的 RenderTexture。输出颜色与深度模板占用约 8 字节/像素，另有每格 4 字节的 CPU 和 GPU 蒙版副本。视口 2560×1440 时输出约 28 MiB。静止时复用合成结果，视口、图片、位置、蒙版或世界变化时更新。修改不透明度只改输出材质。

实际测试要完全重启并使用新版地下背景的内置范例。Player.log 中 GPU stencil probe passed 表示探针验证了方向、透明像素和留空，且已提交首帧。GPU mask unavailable 表示本局改用几何，Using geometry 表示当前图片或相机条件不适合。透明 PNG 使用几何路径避免半透明像素二次混合。不通过模板探针时不修改游戏的相机缓冲。

## 早期 HLSL 原型验证范围

在 Windows PowerShell 7 中运行 ./research/compile-probe.ps1。脚本只调用系统 d3dcompiler_47.dll 编译 BackgroundMask.hlsl 的 Main 入口，目标为 ps_5_0。编译通过说明该像素程序可以生成 D3D11 字节码。它没有创建图形设备、向游戏提交绘制或测量帧耗时。研究文件不进入模组安装包。

## 与游戏对接

- 本机程序集的 SubworldZoneRenderData.GenerateTexture 创建两张无 mipmap 的 RGB24 世界纹理。OnShadersReloaded 将它们绑定为 _WorldZoneIndexTex 和 _WorldZoneTex。OnActiveWorldChanged 写入的索引纹理红通道在太空和非活动区域为 255。着色器通过整数坐标 Load 读取，避免边界插值。需验证图形后端的坐标方向和世界偏移。
- 只画当前世界与视口交集的四边形，排除火箭舱。图片坐标按 Placement 换算，打印舱蒙版单独变换。当前原型只演示一处独立遮罩，正式版本需处理图集偏移、红通道遮罩、多布景及视差。地下背景使用普通透明混合，需与当前 Sprites/Default 的预乘结果对比。
- 实际接入需要匹配 Unity 版本的 ShaderLab 包装、顶点着色器和 AssetBundle。检查材质支持情况，保留几何蒙版回退。不得将编译出的裸字节码当作 Unity Shader 直接加载。
- 对比测试应覆盖固定地图、持续平移、快速缩放、多个小行星、边界渐变和打印舱。记录主线程、GPU 帧耗时和分配量。GPU 方法减少顶点上传，同时增加了纹理采样和被丢弃像素的开销，尤其要检查高分辨率和地图大部分为太空的情况。