#include "Sky.hlsli"

static const float Farthest = 0.99999;

struct VS_INPUT
{
    float3 Position : POSITION;
    float4 Color    : COLOR;
    float2 TexCoord : TEXCOORD;
    float3 Normal   : NORMAL;
};

PS_INPUT main(VS_INPUT input)
{
    PS_INPUT output;

    output.Screen = input.Position.xy * 2.0;
    output.Position = float4(output.Screen, Farthest, 1.0);

    return output;
}
