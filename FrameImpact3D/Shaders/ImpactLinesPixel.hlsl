#include "Impact.hlsli"

float4 main(PS_IN input) : SV_TARGET
{
    float along = input.Corner.x;
    float edge = abs(input.Corner.y);
    float profile = saturate(along * 10.0) * pow(saturate(1.0 - along), 0.7);
    float soft = max(fwidth(edge) * 1.5, 1e-3);
    float body = saturate((profile - edge) / soft);
    float3 color = lerp(Tint.rgb, 1.0, saturate(1.0 - edge * 2.0) * 0.5);

    return Glow(color, body * input.Data.x);
}
