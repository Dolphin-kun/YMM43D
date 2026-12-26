#include "Focus.hlsli"

struct Prepared
{
    float4 Color : SV_Target0;
    float2 Info : SV_Target1;
};

Prepared main(VSOut input)
{
    int2 spot = int2(input.Position.xy);
    int2 last = int2(Full.xy) - 1;
    float4 color = 0.0;
    float nearest = 1e30;
    float covering = 1e30;

    [unroll]
    for (int i = 0; i < 4; i++)
    {
        int2 pixel = min(spot * 2 + int2(i & 1, i >> 1), last);
        float4 texel = First.Load(int3(pixel, 0));
        float depth = Second.Load(int3(pixel, 0)).r;
        float distance = Distance(depth);

        color += texel;

        if (texel.a > Clear || depth >= 1.0)
            nearest = min(nearest, distance);
        else
            covering = min(covering, distance);
    }

    Prepared output;
    output.Color = color * 0.25;
    output.Info = nearest < 1e29 ? float2(nearest, Radius(nearest) * 0.5) : float2(covering, -max(Radius(covering) * 0.5, Clear));

    return output;
}
