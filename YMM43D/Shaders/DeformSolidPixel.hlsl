#define DEFORM_SOLID
#include "Deform.hlsli"
#include "Texture.hlsli"

Texture2D    txDiffuse : register(t0);
SamplerState samLinear : register(s0);

float4 main(PS_IN input) : SV_TARGET
{
    float4 color = input.Color;

    if (input.Textured > 0.5)
        color *= Unpremultiply(txDiffuse.Sample(samLinear, input.TexCoord));

    color.a *= input.Fade;

    clip(color.a - AlphaCutoff);

    color.rgb = ApplyLight(color.rgb, input.Nrm, input.World, input.Position);
    color.rgb = ApplyFog(color.rgb, input.World);
    color.a *= Opacity;
    return color;
}
