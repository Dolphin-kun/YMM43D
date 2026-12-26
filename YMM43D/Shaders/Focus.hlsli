#ifndef YMM43D_FOCUS_HLSLI
#define YMM43D_FOCUS_HLSLI

#include "Screen.hlsli"

cbuffer FocusConstants : register(b0)
{
    float4 Depth;
    float4 Lens;
    float4 Full;
    float4 Half;
};

Texture2D First : register(t0);
Texture2D Second : register(t1);
Texture2D Third : register(t2);
SamplerState Smooth : register(s0);

#define FocusDistance Lens.x
#define Blur          Lens.y
#define MaxRadius     Lens.z
static const uint TileSize = 8;
static const float Clear = 0.001;

float Distance(float depth)
{
    return abs((Depth.y - depth * Depth.w) / (depth * Depth.z - Depth.x));
}

float Radius(float distance)
{
    return min(Blur * abs(1.0 - FocusDistance / max(distance, 1e-4)), MaxRadius);
}

#endif
