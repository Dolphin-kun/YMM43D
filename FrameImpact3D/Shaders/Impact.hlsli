#ifndef YMM43D_IMPACT_HLSLI
#define YMM43D_IMPACT_HLSLI

#include "../../YMM43D/Shaders/Scene.hlsli"

cbuffer ImpactConstants : register(b1)
{
    float4 Center;
    float4 AxisU;
    float4 AxisV;
    float4 AxisW;
    float4 Right;
    float4 Up;
    float4 Tint;
    float4 Aim;
};
#define Progress  Center.w
#define Reach     AxisU.w
#define Width     AxisV.w
#define Extra     AxisW.w
#define Twist     Up.w
#define SceneSize float2(AxisV.w, AxisW.w)
#define AimAngle  Aim.x
#define AimSpread Aim.y
#define Stretch   Aim.z
#define LinesLeave Aim.w

static const float Tau = 6.2831853;
static const float LiftRate = 0.001;

struct VS_IN
{
    float3 Dir : POSITION;
    float4 Seed : TEXCOORD0;
    float2 Corner : TEXCOORD1;
};

struct PS_IN
{
    float4 Pos : SV_POSITION;
    float2 Corner : TEXCOORD0;
    float4 Data : TEXCOORD1;
};

float EaseOut(float t)
{
    float rest = 1.0 - t;
    return 1.0 - rest * rest * rest;
}

float3 InPlane(float angle)
{
    float s, c;
    sincos(angle, s, c);
    return normalize(c * AxisU.xyz + s * AxisV.xyz);
}

float3 ConeDirection(float2 random)
{
    float3 forward = InPlane(AimAngle);
    float3 across = normalize(cross(AxisW.xyz, forward));
    float lowest = cos(AimSpread * 0.5);
    float tilt = 1.0 - random.x * (1.0 - lowest);
    float lean = sqrt(saturate(1.0 - tilt * tilt));

    float s, c;
    sincos(random.y * Tau, s, c);

    return normalize(forward * tilt + (across * c + AxisW.xyz * s) * lean);
}

float3 Side(float3 axis, float3 at)
{
    float3 side = cross(axis, CameraPosition.xyz - at);
    float size = length(side);
    return size > 1e-6 ? side / size : Right.xyz;
}

PS_IN Emit(float3 world, float2 corner, float4 data)
{
    PS_IN output;

    output.Pos = mul(float4(lerp(world, CameraPosition.xyz, LiftRate), 1.0), WorldViewProjection);
    output.Corner = corner;
    output.Data = data;

    return output;
}

float4 Glow(float3 color, float amount)
{
    float strength = max(amount, 0.0) * Tint.a * Opacity;
    return float4(color * strength, saturate(strength));
}

#endif
