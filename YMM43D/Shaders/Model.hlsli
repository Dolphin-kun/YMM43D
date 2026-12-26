#ifndef YMM43D_MODEL_HLSLI
#define YMM43D_MODEL_HLSLI

#include "Lighting.hlsli"
#include "Texture.hlsli"
#include "Instance.hlsli"

Texture2D tex       : register(t0);
Texture2D bumpMap   : register(t5);
Texture2D glowMap   : register(t6);
Texture2D feelMap   : register(t7);
Texture2D shadeMap  : register(t8);
Texture2D mirrorMap : register(t9);
Texture2D sphereMap : register(t12);

SamplerState samp : register(s0);
SamplerState sphereSamp : register(s3);

cbuffer ModelConstants : register(b1)
{
    float4 Uv;
    float4 Bump;
    float4 Glow;
    float4 Shade;
    float4 Feel;
    float4 Mirror;
    float4 Tune;
    float4 SecondUv;
    float4 Cel;
    float4 CameraUp;
    float4 Ramp;
};

#define UvScale       Uv.xy
#define UvOffset      Uv.zw
#define UvSpin        Bump.x
#define BumpScale     Bump.y
#define HasBump       Bump.z
#define CutsOut       Bump.w
#define HasGlow       Glow.a
#define HasShade      Shade.a
#define Metallic      Feel.x
#define Roughness     Feel.y
#define HasFeel       Feel.z
#define SpecularAmount Feel.w
#define MirrorAmount  Mirror.x
#define MirrorLevels  Mirror.y
#define MirrorAmbient Mirror.z
#define HasMirror     Mirror.w
#define MetallicAdd   Tune.x
#define Smoothness    Tune.y
#define MirrorTurn    Tune.z
#define MirrorStrength Tune.w
#define BumpSecond    SecondUv.x
#define GlowSecond    SecondUv.y
#define FeelSecond    SecondUv.z
#define ShadeSecond   SecondUv.w
#define IsCel         Cel.x
#define HasSphere     Cel.y
#define SphereAdds    Cel.z

static const float CelDepth = 1.5;

struct MODEL_IN
{
    float3 Pos : POSITION;
    float4 Col : COLOR;
    float2 Tex : TEXCOORD0;
    float3 Nrm : NORMAL;
    float4 Tan : TANGENT;
    float2 Sec : TEXCOORD1;
};

struct MODEL_PS
{
    float4 Pos   : SV_POSITION;
    float4 Col   : COLOR;
    float2 Tex   : TEXCOORD0;
    float3 Nrm   : NORMAL;
    float3 World : TEXCOORD1;
    float4 Tan   : TANGENT;
    float2 Sec   : TEXCOORD2;
};

MODEL_PS MakeModelVertex(float3 position, float4 color, float2 texCoord, float3 normal, float4 tangent, float2 second, uint instance)
{
    MODEL_PS output;
    output.World = PlaceInstance(mul(float4(position, 1.0), World), instance).xyz;
    output.Pos = ClipPosition(position, output.World);
    output.Col = color;
    output.Tex = texCoord;
    output.Nrm = PlaceInstance(float4(mul(float4(normal, 0.0), NormalMatrix).xyz, 0.0), instance).xyz;
    output.Tan = float4(PlaceInstance(mul(float4(tangent.xyz, 0.0), World), instance).xyz, tangent.w);
    output.Sec = second;
    return output;
}

float2 PlaceUv(float2 uv)
{
    float2 scaled = uv * UvScale;

    if (UvSpin == 0.0)
        return scaled + UvOffset;

    float s = sin(UvSpin);
    float c = cos(UvSpin);

    return float2(c * scaled.x + s * scaled.y, c * scaled.y - s * scaled.x) + UvOffset;
}

float3 BumpNormal(float3 n, float4 tangent, float2 uv)
{
    if (HasBump < 0.5 || dot(tangent.xyz, tangent.xyz) < 1e-8)
        return n;

    float3 t = tangent.xyz - n * dot(n, tangent.xyz);

    if (dot(t, t) < 1e-8)
        return n;

    t = normalize(t);

    float3 b = cross(n, t) * (tangent.w < 0.0 ? -1.0 : 1.0);
    float3 read = bumpMap.Sample(samp, uv).rgb * 2.0 - 1.0;

    read.xy *= BumpScale;

    return normalize(t * read.x + b * read.y + n * read.z);
}

float2 MirrorUv(float3 direction)
{
    float3 d = normalize(direction);

    return float2(
        atan2(d.x, -d.z) * 0.15915494 + 0.5 + MirrorTurn,
        acos(clamp(d.y, -1.0, 1.0)) * 0.31830989);
}

float3 MirrorAt(float3 direction, float level)
{
    return mirrorMap.SampleLevel(samp, MirrorUv(direction), level).rgb * MirrorStrength;
}

float3 SphereAt(float3 n, float3 toEye)
{
    float3 right = normalize(cross(CameraUp.xyz, toEye));
    float3 up = cross(toEye, right);

    return sphereMap.Sample(sphereSamp, float2(dot(n, right), -dot(n, up)) * 0.5 + 0.5).rgb;
}

float3 LightModel(MODEL_PS input, float2 uv, float2 second, float3 lit, float3 shade, float3 worldDx, float3 worldDy)
{
    float metallic = Metallic;
    float roughness = Roughness;

    if (HasFeel > 0.5)
    {
        float4 feel = feelMap.Sample(samp, FeelSecond > 0.5 ? second : uv);

        roughness *= feel.g;
        metallic *= feel.b;
    }

    metallic = saturate(metallic + MetallicAdd);
    roughness = saturate(roughness - Smoothness);

    float3 toEye;
    float3 facing = FaceCamera(input.Nrm, input.World, toEye);
    float3 n = BumpNormal(IsCel > 0.5 ? normalize(input.Nrm) : facing, input.Tan, BumpSecond > 0.5 ? second : uv);

    if (HasSphere > 0.5)
    {
        float3 ball = SphereAt(n, toEye);

        lit = SphereAdds > 0.5 ? lit + ball : lit * ball;
        shade = SphereAdds > 0.5 ? shade + ball * Shade.rgb : shade * ball;
    }

    float3 f0 = lerp(float3(0.04, 0.04, 0.04), lit, metallic);

    float3 sum;
    float3 shine;
    float3 full;
    GatherSurface(n, input.World, worldDx, worldDy, toEye, f0, roughness, Ramp.xy, sum, shine, full);

    float shadow = OcclusionAt(input.Pos);
    float3 ambient = AmbientOf(n);
    float3 bounce = reflect(-toEye, n);
    float3 around = AmbientOf(bounce) * shadow;

    if (HasMirror > 0.5)
    {
        if (MirrorAmbient > 0.0)
            ambient *= lerp(float3(1.0, 1.0, 1.0), MirrorAt(n, max(MirrorLevels - 3.0, 0.0)) * 2.0, MirrorAmbient);

        around = lerp(around, MirrorAt(bounce, saturate(roughness) * max(MirrorLevels - 1.0, 0.0)), saturate(MirrorAmount));
    }

    float3 body = shade * ambient * shadow + lit * sum;

    if (IsCel > 0.5)
    {
        float3 deep = max(lit - (lit - shade) * CelDepth, 0.0);
        float3 total = ambient + full;
        float over = max(max(total.r, max(total.g, total.b)), 1.0);

        body = (lit * (ambient * shadow + sum) + deep * (full - sum)) / over;
    }

    float matte = 1.0 - metallic;
    float gloss = max(lerp(SpecularAmount, 1.0, metallic), IsCel * max(Smoothness, saturate(MirrorAmount)));

    return body * matte + shine * gloss + around * Reflectance(f0, roughness, saturate(dot(n, toEye))) * gloss;
}

float4 ShadeModel(MODEL_PS input)
{
    float3 worldDx = ddx(input.World);
    float3 worldDy = ddy(input.World);

    float2 uv = PlaceUv(input.Tex);
    float2 second = PlaceUv(input.Sec);
    float4 color = input.Col * Unpremultiply(tex.Sample(samp, uv));

    clip(color.a - AlphaCutoff);

#ifdef YMM43D_DEPTH_ONLY
    return color;
#else
    float3 lit = color.rgb;

    float3 shade = HasShade > 0.5
        ? input.Col.rgb * Unpremultiply(shadeMap.Sample(samp, ShadeSecond > 0.5 ? second : uv)).rgb * Shade.rgb
        : lit * Shade.rgb;

    float3 glow = Glow.rgb;

    if (HasGlow > 0.5)
        glow *= Unpremultiply(glowMap.Sample(samp, GlowSecond > 0.5 ? second : uv)).rgb;

    float3 result = lit;

    if (Unlit <= 0.5 && dot(input.Nrm, input.Nrm) >= 1e-8)
        result = LightModel(input, uv, second, lit, shade, worldDx, worldDy);

    color.rgb = ApplyFog(result + glow, input.World);
    color.a = max(color.a, CutsOut) * Opacity;
    return color;
#endif
}

#endif
