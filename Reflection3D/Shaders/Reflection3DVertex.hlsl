#include "Reflection3D.hlsli"

#define LiftRate      0.001

struct VS_IN
{
    float3 Pos : POSITION;
    float3 Nrm : NORMAL;
    float Plane : TEXCOORD0;
};

PS_IN main(VS_IN input)
{
    PS_IN output;

    output.Pos = mul(float4(lerp(input.Pos, LocalEye.xyz, LiftRate), 1.0), WorldViewProjection);
    output.World = mul(float4(input.Pos, 1.0), World).xyz;
    output.Nrm = mul(float4(input.Nrm, 0.0), NormalMatrix).xyz;
    output.Local = input.Pos;
    output.Plane = input.Plane;

    return output;
}
