#include "Outline.hlsli"

static const float Unset = 1e20;

bool InRegion(float2 p)
{
    return all(p >= Region.xy) && all(p < Region.zw);
}

float4 main(float4 position : SV_Position) : SV_Target
{
    float2 p = position.xy;
    float4 best = Seeds.Load(int3(p, 0));
    float bestGap = best.w > 0 ? Measure(p - best.xy) : Unset;

    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 neighbor = p + float2(x, y) * Stroke.w;

            if ((x == 0 && y == 0) || !InRegion(neighbor))
                continue;

            float4 seed = Seeds.Load(int3(neighbor, 0));

            if (seed.w <= 0)
                continue;

            float gap = Measure(p - seed.xy);

            if (gap < bestGap)
            {
                bestGap = gap;
                best = seed;
            }
        }
    }

    return best;
}
