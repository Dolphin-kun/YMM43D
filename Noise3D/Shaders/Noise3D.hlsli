#ifndef YMM43D_NOISE3D_HLSLI
#define YMM43D_NOISE3D_HLSLI

#include "../../YMM43D/Shaders/Scene.hlsli"

struct PS_IN
{
    float4 Pos : SV_POSITION;
    float3 Local : TEXCOORD0;
};

#endif
