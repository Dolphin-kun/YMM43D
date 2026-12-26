#include "Grid.hlsli"

struct VS_IN  { float3 Pos : POSITION; float4 Col : COLOR; float2 Tex : TEXCOORD; };

PS_IN main(VS_IN input)
{
    PS_IN output;
    output.Pos = mul(float4(input.Pos, 1.0), WorldViewProjection);
    output.WorldPos = input.Pos;
    return output;
}
