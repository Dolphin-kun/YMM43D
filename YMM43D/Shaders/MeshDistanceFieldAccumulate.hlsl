#include "MeshDistanceField.hlsli"

groupshared float3 SharedA[LANES];
groupshared float3 SharedB[LANES];
groupshared float3 SharedC[LANES];
groupshared float SharedReach[LANES];

float SolidAngle(float3 p, float3 a, float3 b, float3 c)
{
    a -= p;
    b -= p;
    c -= p;

    float la = length(a);
    float lb = length(b);
    float lc = length(c);

    float above = dot(a, cross(b, c));
    float beside = la * lb * lc + dot(a, b) * lc + dot(a, c) * lb + dot(b, c) * la;

    return 2.0 * atan2(above, beside);
}

float BrickReach()
{
    return sqrt(3.0) * 0.5 * BRICK * CellSize;
}

float ReduceSum(uint lane, float value)
{
    Reduce[lane] = value;
    GroupMemoryBarrierWithGroupSync();

    [unroll]
    for (uint step = LANES / 2; step > 0; step >>= 1)
    {
        if (lane < step)
            Reduce[lane] += Reduce[lane + step];

        GroupMemoryBarrierWithGroupSync();
    }

    float result = Reduce[0];
    GroupMemoryBarrierWithGroupSync();

    return result;
}

[numthreads(BRICK, BRICK, BRICK)]
void main(uint3 cell : SV_DispatchThreadID, uint3 group : SV_GroupID, uint lane : SV_GroupIndex)
{
    bool inField = all(cell < Cells);
    uint index = inField ? IndexOf(cell) : 0;

    CellState state;

    if (Reset != 0 || !inField)
    {
        state.Squared = 1e30;
        state.Winding = 0.0;
        state.Nearest = 0;
        state.Unused = 0;
    }
    else
    {
        state = State[index];
    }

    float3 center = BrickCenter(group);
    float3 p = Origin + (float3(cell) + 0.5) * CellSize;

    float reach = BrickReach();
    float candidate = Bounds[BrickOf(group)] + 2.0 * reach;
    float near = NearReach * reach;
    float far = 0.0;

    [loop]
    for (uint first = 0; first < Count; first += LANES)
    {
        uint mine = first + lane;

        if (mine < Count)
        {
            float3 a, b, c;
            LoadCorners(mine, a, b, c);

            SharedA[lane] = a;
            SharedB[lane] = b;
            SharedC[lane] = c;

            float distance = sqrt(TriangleSquared(center, a, b, c));
            SharedReach[lane] = distance;

            if (distance > near)
                far += SolidAngle(center, a, b, c);
        }

        GroupMemoryBarrierWithGroupSync();

        uint loaded = min(LANES, Count - first);

        [loop]
        for (uint i = 0; i < loaded; i++)
        {
            float distance = SharedReach[i];

            if (distance <= candidate)
            {
                float squared = TriangleSquared(p, SharedA[i], SharedB[i], SharedC[i]);

                if (squared < state.Squared)
                {
                    state.Squared = squared;
                    state.Nearest = First + first + i;
                }
            }

            if (distance <= near)
                state.Winding += SolidAngle(p, SharedA[i], SharedB[i], SharedC[i]);
        }

        GroupMemoryBarrierWithGroupSync();
    }

    state.Winding += ReduceSum(lane, far);

    if (inField)
        State[index] = state;
}
