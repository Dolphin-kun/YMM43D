#include "Impact.hlsli"

static const float SparkTrail = 0.18;

float3 SparkAt(float3 axis, float speed, float age)
{
    float rest = 1.0 - age;
    float travel = 1.0 - pow(rest, 2.5);

    return Center.xyz + axis * Reach * speed * travel - float3(0.0, 1.0, 0.0) * Extra * age * age;
}

PS_IN main(VS_IN input)
{
    float life = 0.45 + 0.55 * input.Seed.y;
    float age = saturate(Progress / life);
    float speed = 0.35 + 0.65 * input.Seed.x;
    float3 axis = ConeDirection(input.Dir.yz);
    float3 head = SparkAt(axis, speed, age);
    float3 tail = SparkAt(axis, speed, max(age - SparkTrail, 0.0));
    float3 trail = head - tail;
    float size = length(trail);
    float3 forward = size > 1e-6 ? trail / size : axis;
    float width = Width * (0.6 + 0.4 * input.Seed.z) * (1.0 - age * age);
    float along = input.Corner.x * 0.5 + 0.5;
    float3 at = lerp(tail - forward * width * 0.5, head + forward * width * 0.5, along);
    float3 world = at + Side(forward, at) * input.Corner.y * width * 0.5;

    return Emit(world, float2(along, input.Corner.y), float4(1.0 - age, age < 1.0 ? 1.0 - age * age : 0.0, 0.0, 0.0));
}
