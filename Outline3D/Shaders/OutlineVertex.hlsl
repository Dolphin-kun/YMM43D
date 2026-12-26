#include "Outline.hlsli"

float4 main(uint id : SV_VertexID) : SV_Position
{
    float2 corner = float2(id & 1, (id >> 1) & 1);
    float2 pixel = lerp(Region.xy, Region.zw, corner);
    float2 ndc = pixel / Target.zw * float2(2, -2) + float2(-1, 1);

    return float4(ndc, 0, 1);
}
