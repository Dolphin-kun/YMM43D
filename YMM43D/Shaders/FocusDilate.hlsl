#include "Focus.hlsli"

float main(VSOut input) : SV_Target
{
    int2 tile = int2(input.Position.xy);
    int2 lastTile = int2((uint2(Half.xy) + TileSize - 1) / TileSize) - 1;
    int span = (int)ceil(MaxRadius * 0.5 / TileSize);
    float reach = 0.0;
    bool isNear = false;

    [loop]
    for (int j = -span; j <= span; j++)
    {
        [loop]
        for (int i = -span; i <= span; i++)
        {
            float2 found = First.Load(int3(clamp(tile + int2(i, j), 0, lastTile), 0)).rg;
            float gap = max(max(abs(i), abs(j)) - 1, 0) * TileSize;
            float widest = max(found.x, found.y);

            isNear = isNear || found.x >= 0.0;

            if (widest > gap)
                reach = max(reach, widest);
        }
    }

    return isNear ? reach : 0.0;
}
