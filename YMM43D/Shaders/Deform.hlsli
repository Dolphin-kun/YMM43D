#ifndef YMM43D_DEFORM_HLSLI
#define YMM43D_DEFORM_HLSLI

#include "Lighting.hlsli"

#ifdef DEFORM_SOLID
struct VS_IN
{
    float3 Position : POSITION;
    float4 Color    : COLOR;
    float3 Normal   : NORMAL;
    float3 Piece    : PIECE;
    float2 TexCoord : TEXCOORD0;
    float  Textured : TEXCOORD1;
};

struct PS_IN
{
    float4 Position : SV_POSITION;
    float4 Color    : COLOR;
    float3 Nrm      : NORMAL;
    float3 World    : TEXCOORD1;
    float  Fade     : TEXCOORD2;
    float2 TexCoord : TEXCOORD3;
    float  Textured : TEXCOORD4;
};
#else
struct VS_IN
{
    float3 Position : POSITION;
    float2 TexCoord : TEXCOORD;

    float3 Piece    : PIECE;
};

struct PS_IN
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD;
    float3 Nrm      : NORMAL;
    float3 World    : TEXCOORD1;
    float  Fade     : TEXCOORD2;
};
#endif

float3 Deform(float3 local, float3 piece);
float  DeformFade(float3 local, float3 piece);

float3 PieceNoise(float3 piece, float seed)
{
    float3 p = piece * 127.1 + seed;

    return frac(sin(float3(
        dot(p, float3(12.9898, 78.233, 37.719)),
        dot(p, float3(93.9898, 67.345, 24.113)),
        dot(p, float3(45.1641, 19.873, 83.155)))) * 43758.5453);
}

float3 RotateAround(float3 position, float3 axis, float angle)
{
    float s = sin(angle);
    float c = cos(angle);

    return position * c + cross(axis, position) * s + axis * dot(axis, position) * (1.0 - c);
}

#endif
