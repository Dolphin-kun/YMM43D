#ifndef YMM43D_DEFORM_VERTEX_HLSLI
#define YMM43D_DEFORM_VERTEX_HLSLI

#include "Deform.hlsli"

static const float NormalStep = 1.0 / 512.0;

#ifdef DEFORM_SOLID
PS_IN main(VS_IN input)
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
#else
PS_IN main(VS_IN input)
{
    float3 here   = Deform(input.Position, input.Piece);
    float3 alongX = Deform(input.Position + float3(NormalStep, 0.0, 0.0), input.Piece);
    float3 alongY = Deform(input.Position + float3(0.0, NormalStep, 0.0), input.Piece);

    PS_IN output;
    output.Position = mul(float4(here, 1.0), WorldViewProjection);
    output.TexCoord = input.TexCoord;
    output.Nrm      = mul(float4(cross((alongY - here) / NormalStep, (alongX - here) / NormalStep), 0.0), NormalMatrix).xyz;
    output.World    = mul(float4(here, 1.0), World).xyz;
    output.Fade     = DeformFade(input.Position, input.Piece);
    return output;
}
#endif

#endif
