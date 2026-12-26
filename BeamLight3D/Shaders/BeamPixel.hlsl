#include "Beam.hlsli"

cbuffer BeamConstants : register(b1)
{
    float4 BeamColor;

    float4 BeamShape;
};

float4 main(PS_IN input) : SV_TARGET
{
    float axial = saturate(input.Local.z);
    float along = pow(saturate(1.0 - axial), BeamShape.x);

    float intensity = saturate(input.Weight * along * BeamColor.a * Opacity);

    return float4(BeamColor.rgb * intensity, intensity);
}
