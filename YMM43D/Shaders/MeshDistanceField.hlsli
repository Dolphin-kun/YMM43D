#ifndef YMM43D_MESHDISTANCEFIELD_HLSLI
#define YMM43D_MESHDISTANCEFIELD_HLSLI

cbuffer FieldConstants : register(b0)
{
    float3 Origin;
    float CellSize;
    uint3 Cells;
    uint First;
    uint Count;
    uint Reset;
    float NearReach;
    uint Unused;
};

struct CellState
{
    float Squared;
    float Winding;
    uint Nearest;
    uint Unused;
};

StructuredBuffer<float3> Corners : register(t0);
RWStructuredBuffer<CellState> State : register(u0);
RWStructuredBuffer<float> Bounds : register(u2);

#define BRICK 4
#define LANES 64
groupshared float Reduce[LANES];

float LengthSquared(float3 v)
{
    return dot(v, v);
}

float EdgeSquared(float3 edge, float3 toPoint)
{
    float along = saturate(dot(edge, toPoint) / max(LengthSquared(edge), 1e-20));

    return LengthSquared(edge * along - toPoint);
}

float TriangleSquared(float3 p, float3 a, float3 b, float3 c)
{
    float3 ba = b - a;
    float3 cb = c - b;
    float3 ac = a - c;
    float3 pa = p - a;
    float3 pb = p - b;
    float3 pc = p - c;
    float3 normal = cross(ba, ac);
    float area = LengthSquared(normal);

    bool outside = area < 1e-20
        || sign(dot(cross(ba, normal), pa)) + sign(dot(cross(cb, normal), pb)) + sign(dot(cross(ac, normal), pc)) < 2.0;

    if (outside)
        return min(min(EdgeSquared(ba, pa), EdgeSquared(cb, pb)), EdgeSquared(ac, pc));

    float height = dot(normal, pa);

    return height * height / area;
}

uint IndexOf(uint3 cell)
{
    return cell.x + Cells.x * (cell.y + Cells.y * cell.z);
}

uint BrickOf(uint3 group)
{
    uint3 bricks = (Cells + BRICK - 1) / BRICK;

    return group.x + bricks.x * (group.y + bricks.y * group.z);
}

float3 BrickCenter(uint3 group)
{
    return Origin + (float3(group) + 0.5) * (BRICK * CellSize);
}

void LoadCorners(uint index, out float3 a, out float3 b, out float3 c)
{
    uint at = (First + index) * 3;

    a = Corners[at];
    b = Corners[at + 1];
    c = Corners[at + 2];
}

#endif
