#ifndef YMM43D_TONE_HLSLI
#define YMM43D_TONE_HLSLI

#include "Screen.hlsli"

cbuffer ToneConstants : register(b0)
{
    float4 Source;
    float4 Second;
    float4 Look;
};

Texture2D SourceMap : register(t0);
SamplerState Smooth : register(s0);

#define Exposure Look.x
#define Compress Look.y
#define Bloom    Look.z
#define Levels   Look.w

float4 Fetch(Texture2D map, float4 area, float2 uv)
{
    float2 inside = clamp(uv * area.zw, area.xy * 0.5, area.zw - area.xy * 0.5);

    return map.SampleLevel(Smooth, inside, 0);
}

float4 Shrink(float2 uv)
{
    float2 t = Source.xy / Source.zw;

    float4 a = Fetch(SourceMap, Source, uv + t * float2(-2.0, -2.0));
    float4 b = Fetch(SourceMap, Source, uv + t * float2(0.0, -2.0));
    float4 c = Fetch(SourceMap, Source, uv + t * float2(2.0, -2.0));
    float4 d = Fetch(SourceMap, Source, uv + t * float2(-1.0, -1.0));
    float4 e = Fetch(SourceMap, Source, uv + t * float2(1.0, -1.0));
    float4 f = Fetch(SourceMap, Source, uv + t * float2(-2.0, 0.0));
    float4 g = Fetch(SourceMap, Source, uv);
    float4 h = Fetch(SourceMap, Source, uv + t * float2(2.0, 0.0));
    float4 i = Fetch(SourceMap, Source, uv + t * float2(-1.0, 1.0));
    float4 j = Fetch(SourceMap, Source, uv + t * float2(1.0, 1.0));
    float4 k = Fetch(SourceMap, Source, uv + t * float2(-2.0, 2.0));
    float4 l = Fetch(SourceMap, Source, uv + t * float2(0.0, 2.0));
    float4 m = Fetch(SourceMap, Source, uv + t * float2(2.0, 2.0));

    return (d + e + i + j) * 0.125 + (a + b + f + g + b + c + g + h + f + g + k + l + g + h + l + m) * 0.03125;
}

float3 Tent(Texture2D map, float4 area, float2 uv)
{
    float2 t = area.xy / area.zw;

    float3 sum = Fetch(map, area, uv).rgb * 4.0;

    sum += (Fetch(map, area, uv + t * float2(-1.0, 0.0)).rgb
          + Fetch(map, area, uv + t * float2(1.0, 0.0)).rgb
          + Fetch(map, area, uv + t * float2(0.0, -1.0)).rgb
          + Fetch(map, area, uv + t * float2(0.0, 1.0)).rgb) * 2.0;

    sum += Fetch(map, area, uv + t * float2(-1.0, -1.0)).rgb
         + Fetch(map, area, uv + t * float2(1.0, -1.0)).rgb
         + Fetch(map, area, uv + t * float2(-1.0, 1.0)).rgb
         + Fetch(map, area, uv + t * float2(1.0, 1.0)).rgb;

    return sum / 16.0;
}

#endif
