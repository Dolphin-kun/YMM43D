#include "Impact.hlsli"

static const float LineStartSpan = 0.2;
static const float LineDelaySpan = 0.3;

float3 PlaneDirection(float fraction)
{
    return InPlane(AimAngle + (fraction - 0.5) * AimSpread);
}

PS_IN main(VS_IN input)
{
    float delay = input.Seed.y * LineDelaySpan;
    float started = Progress >= delay ? 1.0 : 0.0;
    float age = saturate((Progress - delay) / (1.0 - LineDelaySpan));
    float3 axis = LinesLeave > 0.5 ? ConeDirection(input.Dir.yz) : PlaneDirection(input.Dir.x);
    float start = Reach * LineStartSpan * (0.25 + 0.75 * input.Seed.w);
    float tail = start + Reach * EaseOut(age);
    float head = tail + Extra * (0.4 + 0.6 * input.Seed.x);
    float along = input.Corner.x * 0.5 + 0.5;
    float3 at = Center.xyz + axis * lerp(tail, head, along);
    float width = Width * (0.5 + 0.5 * input.Seed.z) * (1.0 - age) * started;
    float3 world = at + Side(axis, at) * input.Corner.y * width * 0.5;

    return Emit(world, float2(along, input.Corner.y), float4((1.0 - age * age) * started, 0.0, 0.0, 0.0));
}
