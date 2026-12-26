#include "Tone.hlsli"

static const float Threshold = 1.0;
static const float Knee = 0.5;

float4 main(VSOut input) : SV_Target
{
    float3 color = Shrink(input.Uv).rgb * Exposure;
    float brightness = max(color.r, max(color.g, color.b));
    float soft = clamp(brightness - Threshold + Knee, 0.0, 2.0 * Knee);
    float share = max(soft * soft / (4.0 * Knee), brightness - Threshold) / max(brightness, 1e-4);

    return float4(color * share, 0.0);
}
