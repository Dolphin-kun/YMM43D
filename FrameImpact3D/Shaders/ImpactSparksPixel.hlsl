#include "Impact.hlsli"

float4 main(PS_IN input) : SV_TARGET
{
    float along = input.Corner.x;
    float edge = abs(input.Corner.y);
    float body = saturate(1.0 - edge * edge) * saturate(along * 3.0) * saturate((1.0 - along) * 8.0);
    float heat = input.Data.x;
    float3 color = lerp(Tint.rgb, 1.0, heat * heat * 0.6);

    return Glow(color, body * (0.5 + heat) * input.Data.y);
}
