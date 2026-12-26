struct VS_IN
{
    float3 Dir : POSITION;
    float4 Seed : TEXCOORD0;
    float2 Corner : TEXCOORD1;
};

float4 main(VS_IN input) : SV_POSITION
{
    return float4(input.Corner, 0.0, 1.0);
}
