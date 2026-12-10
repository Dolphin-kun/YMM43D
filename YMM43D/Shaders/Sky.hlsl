#include "Lighting.hlsli"

cbuffer SkyConstants : register(b1)
{
    matrix Unproject;
    float4 Look;
    float4 Spread;
};

#define Brightness Look.x
#define Level      Look.y
#define Turn       Look.z
#define Fade       Look.w
#define Smear      Spread.x

Texture2D sky : register(t0);
SamplerState samp : register(s0);

static const float Farthest = 0.99999;
static const float SkyDistance = 1e6;

struct VS_INPUT
{
    float3 Position : POSITION;
    float4 Color    : COLOR;
    float2 TexCoord : TEXCOORD;
    float3 Normal   : NORMAL;
};

struct PS_INPUT
{
    float4 Position : SV_Position;
    float2 Screen   : TEXCOORD0;
};

PS_INPUT VSMain(VS_INPUT input)
{
    PS_INPUT output;

    output.Screen = input.Position.xy * 2.0;
    output.Position = float4(output.Screen, Farthest, 1.0);

    return output;
}

float4 PSMain(PS_INPUT input) : SV_Target
{
    float4 front = mul(float4(input.Screen, 0.0, 1.0), Unproject);
    float4 back = mul(float4(input.Screen, 1.0, 1.0), Unproject);
    float3 d = normalize(back.xyz / back.w - front.xyz / front.w);
    float2 uv = float2(atan2(d.x, -d.z) * 0.15915494 + 0.5 + Turn, acos(clamp(d.y, -1.0, 1.0)) * 0.31830989);
    float2 alongX = ddx(uv);
    float2 alongY = ddy(uv);
    alongX.x -= round(alongX.x);
    alongY.x -= round(alongY.x);

    float2 size;
    sky.GetDimensions(size.x, size.y);

    float footprint = max(length(alongX * size), length(alongY * size)) * max(Smear, 1.0);
    float level = max(Level, log2(max(footprint, 1.0)));
    float3 color = Fogged(sky.SampleLevel(samp, uv, level).rgb * Brightness, CameraPosition.xyz, d, SkyDistance);

    return float4(color * Fade, Fade);
}
