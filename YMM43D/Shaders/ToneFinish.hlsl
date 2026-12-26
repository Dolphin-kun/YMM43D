#include "Tone.hlsli"

Texture2D GlowMap : register(t1);

float3 Shoulder(float3 level)
{
    if (Compress <= 0.001)
        return level;

    float start = 1.0 - 0.5 * Compress;
    float room = 1.0 - start;
    float3 over = max(level - start, 0.0);

    return min(level, start) + room * (1.0 - exp(-over / room));
}

float4 main(VSOut input) : SV_Target
{
    float4 scene = Fetch(SourceMap, Source, input.Uv);
    float coverage = scene.a;
    float3 straight = coverage > 1e-5 ? scene.rgb / coverage : 0.0;
    float3 color = Shoulder(straight * Exposure) * coverage;

    if (Bloom > 0.0)
        color += Tent(GlowMap, Second, input.Uv) * (Bloom / max(Levels, 1.0));

    float alpha = saturate(max(coverage, max(color.r, max(color.g, color.b))));

    return float4(min(color, alpha), alpha);
}
