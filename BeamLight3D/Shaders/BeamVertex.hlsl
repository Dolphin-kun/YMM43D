#include "Beam.hlsli"

struct VS_IN
{
    float3 Pos : POSITION;
    float  Weight : TEXCOORD0;
};

PS_IN main(VS_IN input)
{
    PS_IN output;

    output.Pos = mul(float4(input.Pos, 1.0), WorldViewProjection);
    output.Local = input.Pos;
    output.Weight = input.Weight;

    return output;
}
