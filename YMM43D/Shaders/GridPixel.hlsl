#include "Grid.hlsli"

float GridLine(float position, float width)
{
    float distanceToLine = abs(frac(position - 0.5) - 0.5);
    return 1.0 - smoothstep(0, width, distanceToLine);
}

float4 main(PS_IN input) : SV_TARGET
{
    float3 pos = input.WorldPos;

    float alpha = GridLine(pos.x, 0.03) + GridLine(pos.z, 0.03);
    float4 color = float4(0.2, 0.2, 0.2, 1.0);

    float2 axisWidth = min(0.05, max(fwidth(pos.xz), length(pos - CameraPosition.xyz) * 0.008));
    bool onXAxis = abs(pos.z) < axisWidth.y;
    bool onZAxis = abs(pos.x) < axisWidth.x;
    if (onXAxis)      color = float4(0.8, 0.1, 0.1, 1.0);
    else if (onZAxis) color = float4(0.15, 0.35, 0.95, 1.0);
    if (onXAxis || onZAxis) alpha = 1.0;

    if (alpha <= 0.0) discard;

    float distance = length(pos.xz - CameraPosition.xz);
    float fade = 1.0 - smoothstep(10.0, 100.0, distance);

    return float4(color.rgb, alpha * fade * 0.5);
}
