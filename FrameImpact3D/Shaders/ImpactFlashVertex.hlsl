#include "Impact.hlsli"

Texture2D<float> SceneDepth : register(t12);
static const float2 DepthTaps[5] = { float2(0.0, 0.0), float2(4.0, 0.0), float2(-4.0, 0.0), float2(0.0, 4.0), float2(0.0, -4.0) };

float Visibility(float3 world)
{
    if (SceneSize.x <= 0.0)
        return 1.0;

    float4 clip = mul(float4(world, 1.0), WorldViewProjection);

    if (clip.w <= 0.0)
        return 0.0;

    float3 ndc = clip.xyz / clip.w;

    if (any(abs(ndc.xy) > 1.0))
        return 1.0;

    float2 pixel = float2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5) * SceneSize;
    float seen = 0.0;

    [unroll]
    for (int i = 0; i < 5; i++)
    {
        int2 at = int2(clamp(pixel + DepthTaps[i], 0.0, SceneSize - 1.0));
        seen += ndc.z <= SceneDepth.Load(int3(at, 0)) ? 1.0 : 0.0;
    }

    return seen / 5.0;
}

PS_IN main(VS_IN input)
{
    float s, c;
    sincos(Twist, s, c);

    float3 along = c * Right.xyz + s * Up.xyz;
    float3 across = -s * Right.xyz + c * Up.xyz;
    float3 world = Center.xyz + (along * input.Corner.x * Stretch + across * input.Corner.y) * Reach;

    return Emit(world, input.Corner, float4(Visibility(Center.xyz), 0.0, 0.0, 0.0));
}
