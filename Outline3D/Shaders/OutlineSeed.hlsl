#include "Outline.hlsli"

static const float Covered = 0.02;

float4 main(float4 position : SV_Position) : SV_Target
{
    float2 source = ToSource(position.xy);

    if (any(source < 0) || any(source >= Target.zw))
        return 0;

    float2 size;
    Mask.GetDimensions(size.x, size.y);

    if (Mask.SampleLevel(LinearClamp, min(source, Target.zw - 0.5) / size, 0).a < Covered)
        return 0;

    return float4(position.xy, MaskDepth.Load(int3(source, 0)), 1);
}
