#include "Outline.hlsli"

Texture2D BrushImage : register(t7);

bool IsDrawn(float2 p)
{
    return any(p >= Target.zw) || MaskDepth.Load(int3(p, 0)) < 1;
}

bool IsInterior(float2 p)
{
    return IsDrawn(p)
        && IsDrawn(p + float2(2, 0)) && IsDrawn(p - float2(2, 0))
        && IsDrawn(p + float2(0, 2)) && IsDrawn(p - float2(0, 2))
        && IsDrawn(p + float2(1, 1)) && IsDrawn(p - float2(1, 1))
        && IsDrawn(p + float2(1, -1)) && IsDrawn(p - float2(1, -1));
}

float Behind(float depth)
{
    float m33 = DepthMap.x;
    float m34 = DepthMap.y;
    float m43 = DepthMap.z;
    float bias = DepthMap.w;

    if (abs(m34) < 1e-6)
        return saturate(depth + bias * m33);

    float viewZ = m43 / (depth * m34 - m33);
    viewZ += bias * sign(m34);

    return saturate((viewZ * m33 + m43) / (viewZ * m34));
}

struct CompositeOutput
{
    float4 Color : SV_Target;
    float Depth : SV_Depth;
};

CompositeOutput main(float4 position : SV_Position)
{
    float2 p = position.xy - Target.xy;
    float4 seed = Seeds.Load(int3(p, 0));

    if (seed.w <= 0)
        discard;

    if (IsInterior(p))
        discard;

    float edge = Stroke.x + 0.5;
    float gap = Measure(p - seed.xy);

    float alpha = Stroke.y > 0
        ? 1.0 / (1.0 + exp(1.702 * (gap - edge) / Stroke.y))
        : saturate((edge - gap) / Stroke.z + 0.5);

    if (Shape.w > 0.5)
        alpha *= 1 - Mask.Load(int3(p, 0)).a;

    float4 color = StrokeColor;

    if (BrushArea.w > 0.5)
    {
        float2 local = (ToSource(p) - Placement.xy) / BrushArea.x;
        float4 texel = BrushImage.SampleLevel(LinearClamp, local / BrushArea.yz + 0.5, 0);

        color.rgb *= texel.a > 0 ? texel.rgb / texel.a : 0;
        color.a *= texel.a;
    }

    alpha *= color.a;

    if (alpha < 1.0 / 512.0)
        discard;

    CompositeOutput output;
    output.Color = float4(color.rgb, alpha);
    output.Depth = Behind(seed.z);

    return output;
}
