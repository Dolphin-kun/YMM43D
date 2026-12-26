#ifndef YMM43D_OCCLUSION_HLSLI
#define YMM43D_OCCLUSION_HLSLI

cbuffer OcclusionConstants : register(b0)
{
    matrix Unproject;
    float4 Look;
    float4 Full;
};

Texture2D SceneDepth : register(t0);

#define Reach       Look.x
#define PixelScale  Look.y
#define Perspective Look.z

struct VSOut
{
    float4 Position : SV_Position;
};

float DepthAt(int2 pixel)
{
    return SceneDepth.Load(int3(clamp(pixel, int2(0, 0), int2(Full.xy) - 1), 0)).r;
}

float3 ViewOf(int2 pixel, float depth)
{
    float2 ndc = (float2(pixel) + 0.5) / Full.xy * float2(2.0, -2.0) + float2(-1.0, 1.0);
    float4 placed = mul(float4(ndc, depth, 1.0), Unproject);

    return placed.xyz / placed.w;
}

float3 ViewAt(int2 pixel)
{
    return ViewOf(pixel, DepthAt(pixel));
}

#endif
