#ifndef YMM43D_GRID_HLSLI
#define YMM43D_GRID_HLSLI

cbuffer GridConstants : register(b0)
{
    matrix WorldViewProjection;
    float4 CameraPosition;
};
struct PS_IN  { float4 Pos : SV_POSITION; float3 WorldPos : WORLDPOS; };

#endif
