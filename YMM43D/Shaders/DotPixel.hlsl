#include "Standard.hlsli"

float4 main(PS_IN input) : SV_TARGET
{
    float reach = length(input.Tex);
    float cover = saturate((1.0 - reach) / max(fwidth(reach), 1e-5));

    clip(cover - 0.01);

    return float4(input.Col.rgb, input.Col.a * cover * Opacity);
}
