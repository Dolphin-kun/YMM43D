#include "Impact.hlsli"

float4 main(PS_IN input) : SV_TARGET
{
    float2 corner = input.Corner;
    float square = dot(corner, corner);
    float core = exp(-square * 20.0);
    float halo = exp(-square * 4.0) * 0.5;
    float star = exp(-abs(corner.y) * 60.0) * saturate(1.0 - abs(corner.x)) + exp(-abs(corner.x) * 60.0) * saturate(1.0 - abs(corner.y));
    float edge = saturate((1.0 - sqrt(square)) * 4.0);
    float3 color = lerp(Tint.rgb, 1.0, saturate(core * 1.5));

    return Glow(color, (core + halo + star * 0.7) * edge * input.Data.x);
}
