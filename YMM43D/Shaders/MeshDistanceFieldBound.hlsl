#include "MeshDistanceField.hlsli"

float ReduceMin(uint lane, float value)
{
    Reduce[lane] = value;
    GroupMemoryBarrierWithGroupSync();

    [unroll]
    for (uint step = LANES / 2; step > 0; step >>= 1)
    {
        if (lane < step)
            Reduce[lane] = min(Reduce[lane], Reduce[lane + step]);

        GroupMemoryBarrierWithGroupSync();
    }

    float result = Reduce[0];
    GroupMemoryBarrierWithGroupSync();

    return result;
}

[numthreads(BRICK, BRICK, BRICK)]
void main(uint3 group : SV_GroupID, uint lane : SV_GroupIndex)
{
    float3 center = BrickCenter(group);
    float best = 1e30;

    [loop]
    for (uint i = lane; i < Count; i += LANES)
    {
        float3 a, b, c;
        LoadCorners(i, a, b, c);

        best = min(best, TriangleSquared(center, a, b, c));
    }

    float nearest = sqrt(ReduceMin(lane, best));

    if (lane == 0)
    {
        uint brick = BrickOf(group);

        Bounds[brick] = Reset != 0 ? nearest : min(Bounds[brick], nearest);
    }
}
