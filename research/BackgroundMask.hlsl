// Standalone D3D11 pixel-stage experiment. This is not a Unity asset bundle.
// Input coordinates are global grid positions. Zone texture is the game's RGB24
// _WorldZoneIndexTex, sampled as bytes from a linear copy or values 0/255 in R.
// Exclude rocket interiors on the host. PodMask is an isolated coverage texture.
Texture2D<float4> Image : register(t0);
Texture2D<float4> ZoneIndex : register(t1);
Texture2D<float> PodMask : register(t2);
SamplerState LinearClamp : register(s0);
cbuffer Settings : register(b0) {
    float4 imageRect;  // xy origin and zw reciprocal size
    float4 podRect;
    int4 world;        // inclusive min and exclusive max
    float opacity;
    uint keepPod;
};
float4 Main(float4 position:SV_Position,float2 grid:TEXCOORD0):SV_Target {
    int2 cell=int2(floor(grid));
    if(any(cell<world.xy)||any(cell>=world.zw)) discard;
    if(ZoneIndex.Load(int3(cell,0)).r>=1.0) discard;
    float2 uv=(grid-imageRect.xy)*imageRect.zw;
    if(any(uv<0)||any(uv>1)) discard;
    float4 pixel=Image.SampleLevel(LinearClamp,uv,0);
    float2 pod=(grid-podRect.xy)*podRect.zw;
    float hole=0;
    if(keepPod && all(pod>=0) && all(pod<=1))
        hole=PodMask.SampleLevel(LinearClamp,pod,0);
    if(cell.y+1<world.w && ZoneIndex.Load(int3(cell+int2(0,1),0)).r>=1.0){
        float d=saturate((1-frac(grid.y))/0.65);
        pixel.rgb*=lerp(155.0/255.0,1.0,d*(2-d));
    }
    pixel.a*=opacity*(1-saturate(hole));
    return pixel; // SrcAlpha, OneMinusSrcAlpha
}