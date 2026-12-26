#include "Focus.hlsli"

Texture2D Fourth : register(t3);
Texture2D Fifth : register(t4);

float4 main(VSOut input) : SV_Target
{
    int2 pixel = int2(input.Position.xy);
    float4 sharp = First.Load(int3(pixel, 0));
    float blurred = saturate(Radius(Distance(Second.Load(int3(pixel, 0)).r)) - 1.0);
    float4 soft = 0.0;
    float4 front = 0.0;
    float2 share = 0.0;

    [unroll]
    for (int i = 0; i < 4; i++)
    {
        float2 uv = clamp(input.Position.xy * 0.5 + float2(i & 1, i >> 1) - 0.5, 0.5, Half.xy - 0.5) / Half.zw;

        soft += Third.SampleLevel(Smooth, uv, 0);
        front += Fourth.SampleLevel(Smooth, uv, 0) * 0.25;
        share += Fifth.SampleLevel(Smooth, uv, 0).rg * float2(0.25, 1.0);
    }

    sharp = sharp * (1.0 - share.x) + front;

    return share.y > Clear ? lerp(sharp, soft / share.y, blurred) : sharp;
}
