cbuffer FocusConstants : register(b0)
{
    float4 Depth;
    float4 Lens;
    float4 Full;
    float4 Half;
};

Texture2D First : register(t0);
Texture2D Second : register(t1);
Texture2D Third : register(t2);
Texture2D Fourth : register(t3);
SamplerState Smooth : register(s0);

#define FocusDistance Lens.x
#define Blur          Lens.y
#define MaxRadius     Lens.z

static const int Count = 64;
static const uint TileSize = 8;
static const float2 GoldenTurn = float2(-0.73736888, 0.67549029);
static const float Pi = 3.14159265;
static const float Clear = 0.001;

struct VSOut
{
    float4 Position : SV_Position;
    float2 Uv : TEXCOORD0;
};

struct Prepared
{
    float4 Color : SV_Target0;
    float2 Info : SV_Target1;
};

struct Gathered
{
    float4 Color : SV_Target0;
    float Front : SV_Target1;
};

VSOut VSMain(uint id : SV_VertexID)
{
    VSOut output;
    float2 uv = float2((id << 1) & 2, id & 2);

    output.Position = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
    output.Uv = uv;

    return output;
}

float Distance(float depth)
{
    return abs((Depth.y - depth * Depth.w) / (depth * Depth.z - Depth.x));
}

float Radius(float distance)
{
    return min(Blur * abs(1.0 - FocusDistance / max(distance, 1e-4)), MaxRadius);
}

float Noise(float2 position)
{
    return frac(52.9829189 * frac(dot(position, float2(0.06711056, 0.00583715))));
}

Prepared PSPrepare(VSOut input)
{
    int2 spot = int2(input.Position.xy);
    int2 last = int2(Full.xy) - 1;
    float4 color = 0.0;
    float nearest = 1e30;

    [unroll]
    for (int i = 0; i < 4; i++)
    {
        int2 pixel = min(spot * 2 + int2(i & 1, i >> 1), last);
        float4 texel = First.Load(int3(pixel, 0));
        float depth = Second.Load(int3(pixel, 0)).r;

        color += texel;

        if (texel.a > Clear || depth >= 1.0)
            nearest = min(nearest, Distance(depth));
    }

    Prepared output;
    output.Color = color * 0.25;
    output.Info = nearest < 1e29 ? float2(nearest, Radius(nearest) * 0.5) : float2(0.0, -1.0);

    return output;
}

float PSTiles(VSOut input) : SV_Target
{
    int2 tile = int2(input.Position.xy);
    int2 last = int2(Half.xy) - 1;
    float reach = 0.0;

    for (uint y = 0; y < TileSize; y++)
    {
        for (uint x = 0; x < TileSize; x++)
        {
            int3 spot = int3(min(tile * int(TileSize) + int2(x, y), last), 0);

            if (Second.Load(spot).a > Clear)
                reach = max(reach, First.Load(spot).g);
        }
    }

    return reach;
}

float PSDilate(VSOut input) : SV_Target
{
    int2 tile = int2(input.Position.xy);
    int2 lastTile = int2((uint2(Half.xy) + TileSize - 1) / TileSize) - 1;
    int span = (int)ceil(MaxRadius * 0.5 / TileSize);
    float reach = 0.0;

    [loop]
    for (int j = -span; j <= span; j++)
    {
        [loop]
        for (int i = -span; i <= span; i++)
        {
            float other = First.Load(int3(clamp(tile + int2(i, j), 0, lastTile), 0)).r;
            float gap = max(max(abs(i), abs(j)) - 1, 0) * TileSize;

            if (other > gap)
                reach = max(reach, other);
        }
    }

    return reach;
}

Gathered PSGather(VSOut input)
{
    int2 pixel = int2(input.Position.xy);
    float reach = Third.Load(int3(int2(uint2(pixel) / TileSize), 0)).r;

    float4 center = First.Load(int3(pixel, 0));
    float2 info = Second.Load(int3(pixel, 0)).rg;
    float farthest = Distance(1.0);
    float centerDistance = info.y < 0.0 ? farthest : info.x;
    float centerRadius = info.y < 0.0 ? Radius(farthest) * 0.5 : info.y;

    Gathered output;
    output.Color = center;
    output.Front = 0.0;

    if (reach < 0.5)
        return output;

    float cell = reach * reach / Count;
    float centerWeight = 1.0 / max(Pi * centerRadius * centerRadius, 1.0);
    float4 back = center * centerWeight;
    float backWeight = centerWeight;
    float4 front = 0.0;
    float frontWeight = 0.0;
    float turn = Noise(input.Position.xy) * 2.0 * Pi;
    float2 way = float2(cos(turn), sin(turn));
    float2 last = Half.xy - 0.5;

    for (int k = 0; k < Count; k++)
    {
        float along = reach * sqrt((k + 0.5) / Count);
        float2 spot = clamp(input.Position.xy + along * way, 0.5, last);
        way = float2(way.x * GoldenTurn.x - way.y * GoldenTurn.y, way.x * GoldenTurn.y + way.y * GoldenTurn.x);
        float2 found = Second.Load(int3(int2(spot), 0)).rg;

        if (found.y < 0.0)
            continue;

        float4 color = First.SampleLevel(Smooth, spot / Half.zw, 0);
        bool ahead = found.x < centerDistance;
        float radius = ahead ? found.y : min(found.y, centerRadius);
        float weight = saturate(radius - along + 0.5) * cell / max(found.y * found.y, cell);

        if (ahead)
        {
            front += color * weight;
            frontWeight += weight;
        }
        else
        {
            back += color * weight;
            backWeight += weight;
        }
    }

    float share = saturate(frontWeight);
    float4 cover = frontWeight > 1e-5 ? front / frontWeight : 0.0;

    output.Color = lerp(back / backWeight, cover, share);
    output.Front = share;

    return output;
}

float4 PSCombine(VSOut input) : SV_Target
{
    int2 pixel = int2(input.Position.xy);
    float4 sharp = First.Load(int3(pixel, 0));
    float depth = Second.Load(int3(pixel, 0)).r;
    float radius = Radius(Distance(sharp.a > Clear ? depth : 1.0));
    float2 uv = clamp(input.Position.xy * 0.5, 0.5, Half.xy - 0.5) / Half.zw;
    float4 soft = Third.SampleLevel(Smooth, uv, 0);
    float front = Fourth.SampleLevel(Smooth, uv, 0).r;

    return lerp(sharp, soft, max(saturate(radius - 1.0), front));
}
