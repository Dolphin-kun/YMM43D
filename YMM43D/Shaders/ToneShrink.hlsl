#include "Tone.hlsli"

float4 main(VSOut input) : SV_Target
{
    return float4(Shrink(input.Uv).rgb, 0.0);
}
