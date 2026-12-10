#ifndef YMM43D_DEFORM_HLSLI
#define YMM43D_DEFORM_HLSLI

#include "Lighting.hlsli"
#include "Texture.hlsli"

Texture2D    txDiffuse : register(t0);
SamplerState samLinear : register(s0);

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

#ifdef DEFORM_SUPPLIED
float3 Deform(float3 local, float3 piece);
float  DeformFade(float3 local, float3 piece);
#else
float3 Deform(float3 local, float3 piece) { return local; }
float  DeformFade(float3 local, float3 piece) { return 1.0; }
#endif

static const float NormalStep = 1.0 / 512.0;

#ifdef DEFORM_SOLID
PS_IN VSMain(VS_IN input)
{
    float3 here = Deform(input.Position, input.Piece);
    float3 tip  = Deform(input.Position + input.Normal * NormalStep, input.Piece);

    float3 turned = tip - here;

    PS_IN output;
    output.Position = mul(float4(here, 1.0), WorldViewProjection);
    output.Color    = input.Color;
    output.Nrm      = mul(
        float4(dot(turned, turned) > 1e-16 ? normalize(turned) : input.Normal, 0.0), NormalMatrix).xyz;
    output.World    = mul(float4(here, 1.0), World).xyz;
    output.Fade     = DeformFade(input.Position, input.Piece);
    output.TexCoord = input.TexCoord;
    output.Textured = input.Textured;
    return output;
}

float4 PSMain(PS_IN input) : SV_TARGET
{
    float4 color = input.Color;

    if (input.Textured > 0.5)
        color *= Unpremultiply(txDiffuse.Sample(samLinear, input.TexCoord));

    color.a *= input.Fade;

    clip(color.a - AlphaCutoff);

    color.rgb = ApplyLight(color.rgb, input.Nrm, input.World, input.Position);
    color.rgb = ApplyFog(color.rgb, input.World);
    color.a *= Opacity;
    return color;
}
#else
PS_IN VSMain(VS_IN input)
{
    float3 here   = Deform(input.Position, input.Piece);
    float3 alongX = Deform(input.Position + float3(NormalStep, 0.0, 0.0), input.Piece);
    float3 alongY = Deform(input.Position + float3(0.0, NormalStep, 0.0), input.Piece);

    PS_IN output;
    output.Position = mul(float4(here, 1.0), WorldViewProjection);
    output.TexCoord = input.TexCoord;
    output.Nrm      = mul(float4(cross(alongY - here, alongX - here), 0.0), NormalMatrix).xyz;
    output.World    = mul(float4(here, 1.0), World).xyz;
    output.Fade     = DeformFade(input.Position, input.Piece);
    return output;
}

float4 PSMain(PS_IN input) : SV_TARGET
{
    float4 color = Unpremultiply(txDiffuse.Sample(samLinear, input.TexCoord));

    color.a *= input.Fade;

    clip(color.a - AlphaCutoff);

    color.rgb = ApplyLight(color.rgb, input.Nrm, input.World, input.Position);
    color.rgb = ApplyFog(color.rgb, input.World);
    color.a *= Opacity;
    return color;
}
#endif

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
