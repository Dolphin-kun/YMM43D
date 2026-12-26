#include "MeshDistanceField.hlsli"

StructuredBuffer<float3> CornerNormals : register(t1);
RWTexture3D<float> Field : register(u1);
RWTexture3D<float4> Normals : register(u3);

static const float HalfSphere = 6.28318530718;

float3 Barycentric(float3 p, float3 a, float3 b, float3 c)
{
    float3 ab = b - a;
    float3 ac = c - a;
    float3 ap = p - a;

    float d1 = dot(ab, ap);
    float d2 = dot(ac, ap);

    if (d1 <= 0.0 && d2 <= 0.0)
        return float3(1.0, 0.0, 0.0);

    float3 bp = p - b;
    float d3 = dot(ab, bp);
    float d4 = dot(ac, bp);

    if (d3 >= 0.0 && d4 <= d3)
        return float3(0.0, 1.0, 0.0);

    float vc = d1 * d4 - d3 * d2;

    if (vc <= 0.0 && d1 >= 0.0 && d3 <= 0.0)
    {
        float v = d1 / max(d1 - d3, 1e-20);
        return float3(1.0 - v, v, 0.0);
    }

    float3 cp = p - c;
    float d5 = dot(ab, cp);
    float d6 = dot(ac, cp);

    if (d6 >= 0.0 && d5 <= d6)
        return float3(0.0, 0.0, 1.0);

    float vb = d5 * d2 - d1 * d6;

    if (vb <= 0.0 && d2 >= 0.0 && d6 <= 0.0)
    {
        float w = d2 / max(d2 - d6, 1e-20);
        return float3(1.0 - w, 0.0, w);
    }

    float va = d3 * d6 - d5 * d4;

    if (va <= 0.0 && (d4 - d3) >= 0.0 && (d5 - d6) >= 0.0)
    {
        float w = (d4 - d3) / max((d4 - d3) + (d5 - d6), 1e-20);
        return float3(0.0, 1.0 - w, w);
    }

    float scale = 1.0 / max(va + vb + vc, 1e-20);
    float v = vb * scale;
    float w = vc * scale;

    return float3(1.0 - v - w, v, w);
}

[numthreads(BRICK, BRICK, BRICK)]
void main(uint3 cell : SV_DispatchThreadID)
{
    if (any(cell >= Cells))
        return;

    CellState state = State[IndexOf(cell)];

    bool inside = abs(state.Winding) > HalfSphere;
    float distance = sqrt(state.Squared);

    Field[cell] = inside ? -distance : distance;

    uint at = state.Nearest * 3;
    float3 a = Corners[at];
    float3 b = Corners[at + 1];
    float3 c = Corners[at + 2];

    float3 p = Origin + (float3(cell) + 0.5) * CellSize;
    float3 weights = Barycentric(p, a, b, c);
    float3 closest = a * weights.x + b * weights.y + c * weights.z;

    float3 normal = CornerNormals[at] * weights.x + CornerNormals[at + 1] * weights.y + CornerNormals[at + 2] * weights.z;
    float3 away = (p - closest) * (inside ? -1.0 : 1.0);

    if (dot(normal, normal) < 1e-12)
        normal = cross(b - a, c - a);

    if (dot(away, away) > 1e-12 && dot(normal, away) < 0.0)
        normal = -normal;

    Normals[cell] = float4(dot(normal, normal) > 1e-12 ? normalize(normal) : float3(0.0, 0.0, 0.0), 0.0);
}
