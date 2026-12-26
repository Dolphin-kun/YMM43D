#include "Focus.hlsli"

static const int Count = 48;
static const float2 GoldenTurn = float2(-0.73736888, 0.67549029);
static const float Pi = 3.14159265;

struct Gathered
{
    float4 Soft : SV_Target0;
    float4 Front : SV_Target1;
    float2 Share : SV_Target2;
};

float Noise(float2 position)
{
    return frac(52.9829189 * frac(dot(position, float2(0.06711056, 0.00583715))));
}

bool IsAhead(float2 found, float distance, bool isOwn)
{
    return found.x < distance && (isOwn || found.y >= 0.0);
}

Gathered main(VSOut input)
{
    int2 pixel = int2(input.Position.xy);
    float reach = Third.Load(int3(int2(uint2(pixel) / TileSize), 0)).r;
    float4 center = First.Load(int3(pixel, 0));
    float2 info = Second.Load(int3(pixel, 0)).rg;
    float farthest = Distance(1.0);
    bool isHole = info.y < 0.0;
    bool isOwn = !isHole && info.x < farthest;
    float radius = info.x < farthest ? abs(info.y) : 0.0;
    float blurred = saturate(abs(info.y) * 2.0 - 1.0);

    Gathered output;
    output.Soft = center * blurred;
    output.Front = 0.0;
    output.Share = float2(0.0, blurred);

    if (reach < 0.5)
        return output;

    float4 seen = center * 1e-3;
    float seenShare = 1e-3;
    float4 hidden = 0.0;
    float hiddenShare = 0.0;
    float hiddenWeight = 0.0;
    float4 front = 0.0;
    float share = 0.0;
    float turn = Noise(input.Position.xy) * 2.0 * Pi;
    float2 way = float2(cos(turn), sin(turn));
    float2 last = Half.xy - 0.5;

    for (int k = 0; k < Count; k++)
    {
        float along = (k + 0.5) / Count;
        float area = along * 2.0 / Count;
        float2 near = clamp(input.Position.xy + way * along * radius, 0.5, last);
        float2 far = clamp(input.Position.xy + way * along * reach, 0.5, last);
        int3 nearSpot = int3(int2(near), 0);
        int3 farSpot = int3(int2(far), 0);
        float2 under = Second.Load(nearSpot).rg;
        float2 found = Second.Load(farSpot).rg;

        way = float2(way.x * GoldenTurn.x - way.y * GoldenTurn.y, way.x * GoldenTurn.y + way.y * GoldenTurn.x);

        if (!IsAhead(under, info.x, isOwn))
        {
            float4 color = First.Load(nearSpot);
            float ratio = under.x < farthest ? max(under.y, 0.0) / max(radius, 1e-3) : 0.0;
            float behind = isHole && under.y < 0.0 ? 0.0 : saturate((0.7 - ratio) / 0.3);
            float weight = behind / max(along * along, ratio * ratio);

            seen += color * area * (1.0 - behind);
            seenShare += area * (1.0 - behind);
            hidden += color * weight;
            hiddenWeight += weight;
            hiddenShare += area * behind;
        }

        if (IsAhead(found, info.x, isOwn))
        {
            float spread = max(abs(found.y), 1e-3);
            float weight = saturate(spread - along * reach + 0.5) * min(area * reach * reach / (spread * spread), 1.0);

            front += First.Load(farSpot) * weight;
            share += weight;
        }
    }

    float whole = seenShare + hiddenShare;
    float4 back = (seen + hidden * hiddenShare / max(hiddenWeight, 1e-6)) / whole;

    front /= max(share, 1.0);
    share = saturate(share);

    output.Soft = (back * (1.0 - share) + front) * blurred;
    output.Front = front;
    output.Share.x = isHole ? 1.0 - (1.0 - share) * (1.0 - blurred * seenShare / whole) : share;

    return output;
}
