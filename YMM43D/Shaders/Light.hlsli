#ifndef YMM43D_LIGHT_HLSLI
#define YMM43D_LIGHT_HLSLI

struct Light
{
    float4 Vector;

    float4 Color;

    float4 Cone;

    float4 Edge;

    matrix Shadow;
};

StructuredBuffer<Light> Lights : register(t1);

Texture2DArray ShadowMaps : register(t2);
SamplerComparisonState ShadowSampler : register(s1);

static const float ShadowLift = 0.02;

static const float PointFaceScale = 1.05;

static const float MaxSlopeBias = 0.1;

static const int ShadowTapCount = 12;

static const float SharpTexels = 1.5;

static const float SoftGrowth = 2.0;

static const float SunSpread = 0.08;

static const float2 ShadowTaps[ShadowTapCount] =
{
    float2(-0.326, -0.406), float2(-0.840, -0.074), float2(-0.696, 0.457), float2(-0.203, 0.621),
    float2(0.962, -0.195), float2(0.473, -0.480), float2(0.519, 0.767), float2(0.185, -0.893),
    float2(0.507, 0.064), float2(0.896, 0.412), float2(-0.322, -0.933), float2(-0.792, -0.598),
};

bool IsPointLight(Light light)
{
    return light.Vector.w > 0.5 && light.Vector.w < 1.5;
}

int PointFaceOf(Light light, float3 world)
{
    float3 offset = world - light.Vector.xyz;
    float3 span = abs(offset);

    if (span.x >= span.y && span.x >= span.z)
        return offset.x > 0.0 ? 0 : 1;

    if (span.y >= span.z)
        return offset.y > 0.0 ? 2 : 3;

    return offset.z > 0.0 ? 4 : 5;
}

static const float3 PointForwards[6] =
{
    float3(1.0, 0.0, 0.0), float3(-1.0, 0.0, 0.0),
    float3(0.0, 1.0, 0.0), float3(0.0, -1.0, 0.0),
    float3(0.0, 0.0, 1.0), float3(0.0, 0.0, -1.0),
};

static const float3 PointRights[6] =
{
    float3(0.0, 0.0, 1.0), float3(0.0, 0.0, -1.0),
    float3(1.0, 0.0, 0.0), float3(-1.0, 0.0, 0.0),
    float3(-1.0, 0.0, 0.0), float3(1.0, 0.0, 0.0),
};

static const float3 PointAboves[6] =
{
    float3(0.0, 1.0, 0.0), float3(0.0, 1.0, 0.0),
    float3(0.0, 0.0, 1.0), float3(0.0, 0.0, 1.0),
    float3(0.0, 1.0, 0.0), float3(0.0, 1.0, 0.0),
};

float3 ProjectOnPointFace(Light light, float3 world, int face)
{
    float3 offset = world - light.Vector.xyz;
    float3 right = PointRights[face];
    float3 above = PointAboves[face];

    float along = max(dot(offset, PointForwards[face]), 1e-6);
    float far = light.Color.a;
    float near = max(far * 0.01, 0.01);

    float2 flat = float2(dot(offset, right), dot(offset, above)) / (along * PointFaceScale);

    return float3(flat * float2(0.5, -0.5) + 0.5, far * (along - near) / ((far - near) * along));
}

float3 ProjectOnShadowMap(Light light, float3 world)
{
    float4 placed = mul(float4(world, 1.0), light.Shadow);
    placed.xyz /= max(placed.w, 1e-6);

    return float3(placed.xy * float2(0.5, -0.5) + 0.5, placed.z);
}

float3 ProjectShadow(Light light, float3 world, int face)
{
    return IsPointLight(light) ? ProjectOnPointFace(light, world, face) : ProjectOnShadowMap(light, world);
}

bool IsOnShadowMap(Light light, float3 world, float3 coordinate)
{
    if (IsPointLight(light))
        return coordinate.z > 0.0 && coordinate.z < 1.0;

    float4 placed = mul(float4(world, 1.0), light.Shadow);

    return placed.w > 0.0
        && coordinate.z > 0.0 && coordinate.z < 1.0
        && all(coordinate.xy >= 0.0) && all(coordinate.xy <= 1.0);
}

float2 DepthSlope(float3 center, float3 alongX, float3 alongY)
{
    float3 dx = alongX - center;
    float3 dy = alongY - center;

    float det = dx.x * dy.y - dx.y * dy.x;

    if (abs(det) < 1e-12)
        return float2(0.0, 0.0);

    return float2(dy.y * dx.z - dx.y * dy.z, dx.x * dy.z - dy.x * dx.z) / det;
}

float LightDistance(Light light, float depth)
{
    float far = light.Color.a;
    float near = max(far * 0.01, 0.01);

    return far * near / max(far - depth * (far - near), 1e-6);
}

float Penumbra(Light light, float3 world, float3 center, float blocker, float radius)
{
    if (light.Vector.w < 0.5)
    {
        float3 toLight = light.Vector.xyz;
        float3 side = normalize(cross(toLight, abs(toLight.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0)));
        float depthPerUnit = max(abs(ProjectOnShadowMap(light, world + toLight).z - center.z), 1e-6);
        float mapPerUnit = length(ProjectOnShadowMap(light, world + side).xy - center.xy);

        return (center.z - blocker) / depthPerUnit * SunSpread * mapPerUnit;
    }

    float receiver = LightDistance(light, center.z);
    float stop = LightDistance(light, blocker);

    return radius * saturate((receiver - stop) / max(stop, 1e-4) * SoftGrowth);
}

float ShadowAt(Light light, float3 world, float3 worldDx, float3 worldDy, float3 normal, float lambert)
{
    int slice = (int)light.Edge.y;

    if (slice < 0)
        return 1.0;

    float3 lifted = world + normal * (ShadowLift * (2.0 - lambert));

    int face = IsPointLight(light) ? PointFaceOf(light, lifted) : 0;

    float3 center = ProjectShadow(light, lifted, face);

    if (!IsOnShadowMap(light, lifted, center))
        return 1.0;

    float2 slope = DepthSlope(
        center,
        ProjectShadow(light, lifted + worldDx, face),
        ProjectShadow(light, lifted + worldDy, face));

    float radius = light.Edge.w;
    float turn = frac(sin(dot(world, float3(12.9898, 78.233, 37.719))) * 43758.5453) * 6.2831853;
    float s = sin(turn);
    float c = cos(turn);

    float3 mapSize;
    ShadowMaps.GetDimensions(mapSize.x, mapSize.y, mapSize.z);

    int layer = slice + face;
    int2 lastTexel = int2(mapSize.xy) - 1;
    float blockers = 0.0;
    float found = 0.0;

    [unroll]
    for (int b = 0; b < ShadowTapCount; b++)
    {
        float2 tap = ShadowTaps[b];
        float2 offset = float2(tap.x * c - tap.y * s, tap.x * s + tap.y * c) * radius;
        int2 texel = clamp(int2((center.xy + offset) * mapSize.xy), int2(0, 0), lastTexel);
        float depth = ShadowMaps.Load(int4(texel, layer, 0)).r;
        float bias = clamp(dot(slope, offset), -MaxSlopeBias, MaxSlopeBias);

        if (depth < center.z + bias)
        {
            blockers += depth;
            found += 1.0;
        }
    }

    if (found < 0.5)
        return 1.0;

    float sharp = SharpTexels / mapSize.x;
    float spread = clamp(Penumbra(light, lifted, center, blockers / found, radius), sharp, max(radius, sharp));

    float lit = ShadowMaps.SampleCmpLevelZero(ShadowSampler, float3(center.xy, layer), center.z);

    [unroll]
    for (int i = 0; i < ShadowTapCount; i++)
    {
        float2 tap = ShadowTaps[i];
        float2 offset = float2(tap.x * c - tap.y * s, tap.x * s + tap.y * c) * spread;

        float bias = clamp(dot(slope, offset), -MaxSlopeBias, MaxSlopeBias);

        lit += ShadowMaps.SampleCmpLevelZero(
            ShadowSampler, float3(center.xy + offset, layer), center.z + bias);
    }

    return lerp(1.0, lit / (ShadowTapCount + 1), saturate(light.Edge.z));
}

#endif
