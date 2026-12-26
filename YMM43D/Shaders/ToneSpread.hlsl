#include "Tone.hlsli"

float4 main(VSOut input) : SV_Target
{
    return float4(Tent(SourceMap, Source, input.Uv), 0.0);
}
