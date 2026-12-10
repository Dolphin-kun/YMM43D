cbuffer ToneConstants : register(b0)
{
    float4 Source;
    float4 Second;
    float4 Look;
};

Texture2D SourceMap : register(t0);
Texture2D GlowMap : register(t1);
SamplerState Smooth : register(s0);

#define Exposure Look.x
#define Compress Look.y
#define Bloom    Look.z
#define Levels   Look.w

static const float Threshold = 1.0;
static const float Knee = 0.5;

struct VSOut
{
    float4 Position : SV_Position;
    float2 Uv : TEXCOORD0;
};

VSOut VSMain(uint id : SV_VertexID)
{
    VSOut output;
    float2 uv = float2((id << 1) & 2, id & 2);

    output.Position = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
    output.Uv = uv;

    return output;
}

float4 Fetch(Texture2D map, float4 area, float2 uv)
{
    float2 inside = clamp(uv * area.zw, area.xy * 0.5, area.zw - area.xy * 0.5);

    return map.SampleLevel(Smooth, inside, 0);
}

float4 Shrink(float2 uv)
{
    float2 t = Source.xy / Source.zw;

    float4 a = Fetch(SourceMap, Source, uv + t * float2(-2.0, -2.0));
    float4 b = Fetch(SourceMap, Source, uv + t * float2(0.0, -2.0));
    float4 c = Fetch(SourceMap, Source, uv + t * float2(2.0, -2.0));
    float4 d = Fetch(SourceMap, Source, uv + t * float2(-1.0, -1.0));
    float4 e = Fetch(SourceMap, Source, uv + t * float2(1.0, -1.0));
    float4 f = Fetch(SourceMap, Source, uv + t * float2(-2.0, 0.0));
    float4 g = Fetch(SourceMap, Source, uv);
    float4 h = Fetch(SourceMap, Source, uv + t * float2(2.0, 0.0));
    float4 i = Fetch(SourceMap, Source, uv + t * float2(-1.0, 1.0));
    float4 j = Fetch(SourceMap, Source, uv + t * float2(1.0, 1.0));
    float4 k = Fetch(SourceMap, Source, uv + t * float2(-2.0, 2.0));
    float4 l = Fetch(SourceMap, Source, uv + t * float2(0.0, 2.0));
    float4 m = Fetch(SourceMap, Source, uv + t * float2(2.0, 2.0));

    return (d + e + i + j) * 0.125 + (a + b + f + g + b + c + g + h + f + g + k + l + g + h + l + m) * 0.03125;
}

float3 Tent(Texture2D map, float4 area, float2 uv)
{
    float2 t = area.xy / area.zw;

    float3 sum = Fetch(map, area, uv).rgb * 4.0;

    sum += (Fetch(map, area, uv + t * float2(-1.0, 0.0)).rgb
          + Fetch(map, area, uv + t * float2(1.0, 0.0)).rgb
          + Fetch(map, area, uv + t * float2(0.0, -1.0)).rgb
          + Fetch(map, area, uv + t * float2(0.0, 1.0)).rgb) * 2.0;

    sum += Fetch(map, area, uv + t * float2(-1.0, -1.0)).rgb
         + Fetch(map, area, uv + t * float2(1.0, -1.0)).rgb
         + Fetch(map, area, uv + t * float2(-1.0, 1.0)).rgb
         + Fetch(map, area, uv + t * float2(1.0, 1.0)).rgb;

    return sum / 16.0;
}

float3 Shoulder(float3 level)
{
    if (Compress <= 0.001)
        return level;

    float start = 1.0 - 0.5 * Compress;
    float room = 1.0 - start;
    float3 over = max(level - start, 0.0);

    return min(level, start) + room * (1.0 - exp(-over / room));
}

float4 PSPick(VSOut input) : SV_Target
{
    float3 color = Shrink(input.Uv).rgb * Exposure;
    float brightness = max(color.r, max(color.g, color.b));
    float soft = clamp(brightness - Threshold + Knee, 0.0, 2.0 * Knee);
    float share = max(soft * soft / (4.0 * Knee), brightness - Threshold) / max(brightness, 1e-4);

    return float4(color * share, 0.0);
}

float4 PSShrink(VSOut input) : SV_Target
{
    return float4(Shrink(input.Uv).rgb, 0.0);
}

float4 PSSpread(VSOut input) : SV_Target
{
    return float4(Tent(SourceMap, Source, input.Uv), 0.0);
}

float4 PSFinish(VSOut input) : SV_Target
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
