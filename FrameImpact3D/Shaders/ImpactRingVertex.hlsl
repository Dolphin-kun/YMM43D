#include "Impact.hlsli"

PS_IN main(VS_IN input)
{
    float delay = input.Seed.x;
    float started = Progress > delay ? 1.0 : 0.0;
    float age = saturate((Progress - delay) / max(1.0 - delay, 1e-3));
    float radius = Reach * EaseOut(age);
    float thickness = max(Width * (0.3 + 0.7 * (1.0 - age)) * 0.5, 1e-4);
    float extent = (radius + thickness * 3.0) * started;
    float3 world = Center.xyz + (AxisU.xyz * input.Corner.x + AxisV.xyz * input.Corner.y) * extent;

    return Emit(world, input.Corner * extent, float4(radius, thickness, pow(1.0 - age, 1.5), 0.0));
}
