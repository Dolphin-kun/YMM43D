#include "Occlusion.hlsli"

static const int Count = 16;
static const float2 GoldenTurn = float2(-0.73736888, 0.67549029);
static const float Pi = 3.14159265;
static const float Rise = 0.1;
static const float Boost = 3.3;
static const float MostSpread = 256.0;

float3 Nearer(float3 center, float3 ahead, float3 behind)
{
    return abs(ahead.z - center.z) < abs(center.z - behind.z) ? ahead - center : center - behind;
}

float Noise(float2 position)
{
    return frac(52.9829189 * frac(dot(position, float2(0.06711056, 0.00583715))));
}

float main(VSOut input) : SV_Target
{
    int2 pixel = int2(input.Position.xy) * 2;
    float depth = DepthAt(pixel);

    if (depth >= 1.0)
        return 1.0;

    float3 center = ViewOf(pixel, depth);
    float3 alongX = Nearer(center, ViewAt(pixel + int2(1, 0)), ViewAt(pixel - int2(1, 0)));
    float3 alongY = Nearer(center, ViewAt(pixel + int2(0, 1)), ViewAt(pixel - int2(0, 1)));
    float3 normal = normalize(cross(alongX, alongY));

    if (dot(normal, center) > 0.0)
        normal = -normal;

    float distance = Perspective > 0.5 ? max(abs(center.z), 1e-4) : 1.0;
    float spread = min(Reach * PixelScale / distance, MostSpread);

    if (spread < 1.0)
        return 1.0;

    float turn = Noise(input.Position.xy) * 2.0 * Pi;
    float2 way = float2(cos(turn), sin(turn));
    float reachSquared = Reach * Reach;
    float sum = 0.0;

    for (int k = 0; k < Count; k++)
    {
        float along = spread * sqrt((k + 0.5) / Count);
        int2 spot = pixel + int2(way * along);
        way = float2(way.x * GoldenTurn.x - way.y * GoldenTurn.y, way.x * GoldenTurn.y + way.y * GoldenTurn.x);

        float3 toward = ViewAt(spot) - center;
        float squared = dot(toward, toward);
        float rise = dot(toward, normal) * rsqrt(max(squared, 1e-8));

        sum += saturate(rise - Rise) * saturate(1.0 - squared / reachSquared);
    }

    return saturate(1.0 - sum / Count * Boost);
}
