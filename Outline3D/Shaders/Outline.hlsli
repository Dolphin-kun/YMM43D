#ifndef YMM43D_OUTLINE_HLSLI
#define YMM43D_OUTLINE_HLSLI

cbuffer OutlineConstants : register(b2)
{
    float4 Region;
    float4 Target;
    float4 Inverse;
    float4 Placement;
    float4 Stroke;
    float4 Shape;
    float4 StrokeColor;
    float4 BrushArea;
    float4 DepthMap;
};

Texture2D Mask : register(t4);
Texture2D<float> MaskDepth : register(t5);
Texture2D<float4> Seeds : register(t6);
SamplerState LinearClamp : register(s3);

float Measure(float2 v)
{
    if (Shape.x > 0.5)
        return max(abs(v.x), abs(v.y));

    float len = length(v);

    if (len < 1e-4)
        return 0;

    float sector = 6.2831853 / Shape.y;
    float angle = atan2(v.y, v.x);
    float face = (floor(angle / sector) + 0.5) * sector;

    return len * cos(angle - face) / Shape.z;
}

float2 ToSource(float2 p)
{
    float2 v = p - Placement.xy - Placement.zw;

    return Placement.xy + float2(Inverse.x * v.x + Inverse.y * v.y, Inverse.z * v.x + Inverse.w * v.y);
}

#endif
