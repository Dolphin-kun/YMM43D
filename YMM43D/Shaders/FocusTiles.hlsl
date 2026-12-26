#include "Focus.hlsli"

float2 main(VSOut input) : SV_Target
{
    int2 tile = int2(input.Position.xy);
    int2 last = int2(Half.xy) - 1;
    float2 reach = float2(-1.0, 0.0);

    for (uint y = 0; y < TileSize; y++)
    {
        for (uint x = 0; x < TileSize; x++)
        {
            int3 spot = int3(min(tile * int(TileSize) + int2(x, y), last), 0);
            float2 info = First.Load(spot).rg;

            if (Second.Load(spot).a > Clear)
                reach.x = max(reach.x, info.y);
            else if (info.y < 0.0 && info.x < FocusDistance)
                reach.y = max(reach.y, -info.y);
        }
    }

    return reach;
}
