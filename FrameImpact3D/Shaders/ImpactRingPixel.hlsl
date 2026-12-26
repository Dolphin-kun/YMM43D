#include "Impact.hlsli"

static const float ArcSoftness = 0.3;

float ArcMask(float2 local)
{
    if (AimSpread >= Tau - 1e-3)
        return 1.0;

    float delta = atan2(local.y, local.x) - AimAngle;
    delta = delta - Tau * floor((delta + 3.14159265) / Tau);

    return saturate((AimSpread * 0.5 - abs(delta)) / ArcSoftness + 0.5);
}

float4 main(PS_IN input) : SV_TARGET
{
    float distance = length(input.Corner);
    float radius = input.Data.x;
    float offset = (distance - radius) / input.Data.y;
    float band = exp(-offset * offset * 2.0);
    float inner = distance < radius ? pow(distance / max(radius, 1e-4), 6.0) * 0.35 : 0.0;
    float3 color = lerp(Tint.rgb, 1.0, band * band * 0.6);

    return Glow(color, (band + inner) * input.Data.z * ArcMask(input.Corner));
}
