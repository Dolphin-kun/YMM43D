#ifndef YMM43D_BEAM_HLSLI
#define YMM43D_BEAM_HLSLI

#include "../../YMM43D/Shaders/Scene.hlsli"

struct PS_IN
{
    float4 Pos : SV_POSITION;
    float3 Local : TEXCOORD0;
    float  Weight : TEXCOORD1;
};

#endif
