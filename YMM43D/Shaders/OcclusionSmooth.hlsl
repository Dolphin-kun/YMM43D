#include "Occlusion.hlsli"

Texture2D Raw : register(t1);

float main(VSOut input) : SV_Target
{
    int2 pixel = int2(input.Position.xy);
    int2 last = int2(Full.zw) - 1;
    float depth = DepthAt(pixel * 2);

    if (depth >= 1.0)
        return 1.0;

    float center = abs(ViewOf(pixel * 2, depth).z);
    float total = 0.0;
    float weight = 0.0;

    [unroll]
    for (int y = -2; y <= 2; y++)
    {
        [unroll]
        for (int x = -2; x <= 2; x++)
        {
            int2 at = clamp(pixel + int2(x, y), int2(0, 0), last);
            float other = abs(ViewAt(at * 2).z);
            float share = saturate(1.0 - abs(other - center) / Reach) + (x == 0 && y == 0 ? 1e-3 : 0.0);

            total += Raw.Load(int3(at, 0)).r * share;
            weight += share;
        }
    }

    return total / weight;
}
