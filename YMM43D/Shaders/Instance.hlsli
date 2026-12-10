#ifndef YMM43D_INSTANCE_HLSLI
#define YMM43D_INSTANCE_HLSLI

#include "Scene.hlsli"

struct InstanceMatrix
{
    float4 Row0;
    float4 Row1;
    float4 Row2;
    float4 Row3;
};

StructuredBuffer<InstanceMatrix> Instances : register(t11);

cbuffer InstanceConstants : register(b3)
{
    float4 Instancing;
};

float4 PlaceInstance(float4 value, uint instance)
{
    if (Instancing.x < 0.5)
        return value;

    InstanceMatrix placed = Instances[instance];

    return value.x * placed.Row0 + value.y * placed.Row1 + value.z * placed.Row2 + value.w * placed.Row3;
}

float4 ClipPosition(float3 position, float3 world)
{
    if (Instancing.x < 0.5)
        return mul(float4(position, 1.0), WorldViewProjection);

    return mul(mul(NormalMatrix, float4(world, 1.0)), WorldViewProjection);
}

#endif
