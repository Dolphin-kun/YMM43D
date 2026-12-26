#ifndef YMM43D_LIGHTING_HLSLI
#define YMM43D_LIGHTING_HLSLI

#include "Scene.hlsli"

Texture2D Occlusion : register(t10);
SamplerState OcclusionSampler : register(s2);

float OcclusionAt(float4 position)
{
    if (OcclusionStrength <= 0.0)
        return 1.0;

    float2 size;
    Occlusion.GetDimensions(size.x, size.y);

    return lerp(1.0, Occlusion.SampleLevel(OcclusionSampler, position.xy * 0.5 / size, 0).r, OcclusionStrength);
}

float LightFalloff(Light light, float3 world, out float3 toLight)
{
    float3 offset = light.Vector.xyz - world;
    float distance = length(offset);

    toLight = distance > 1e-6 ? offset / distance : float3(0.0, 0.0, 1.0);

    float fade = saturate(1.0 - distance / max(light.Color.a, 1e-6));
    fade *= fade;

    if (light.Vector.w < 1.5)
        return fade;

    float aligned = dot(-toLight, light.Cone.xyz);
    float cone = saturate((aligned - light.Cone.w) / max(light.Edge.x - light.Cone.w, 1e-4));

    return fade * cone * cone;
}

float3 AmbientOf(float3 normal)
{
    if (Ground.a <= 0.0)
        return Ambient.rgb;

    return lerp(Ground.rgb, Ambient.rgb, saturate(normal.y * 0.5 + 0.5));
}

float Tone(float level)
{
    if (ToonSteps < 2.0)
        return level;

    float steps = ToonSteps - 1.0;
    float soft = max(ToonFeather, 0.002);

    float scaled = saturate(level) * steps;
    float stair = floor(scaled);
    float edge = smoothstep(0.5 - soft, 0.5 + soft, scaled - stair);

    return (stair + edge) / steps;
}

float3 FaceCamera(float3 normal, float3 world, out float3 toEye)
{
    float3 n = normalize(normal);
    float3 offset = CameraPosition.xyz - world;
    float distance = length(offset);

    toEye = distance > 1e-6 ? offset / distance : n;

    return dot(n, toEye) < 0.0 ? -n : n;
}

void GatherLight(
    float3 n,
    float3 world,
    float3 worldDx,
    float3 worldDy,
    float3 toEye,
    out float3 sum,
    out float3 shine)
{
    sum = float3(0.0, 0.0, 0.0);
    shine = float3(0.0, 0.0, 0.0);

    int count = (int)LightCount;

    for (int i = 0; i < count; i++)
    {
        Light light = Lights[i];

        float3 toLight = light.Vector.xyz;
        float fade = 1.0;

        if (light.Vector.w > 0.5)
            fade = LightFalloff(light, world, toLight);

        float lambert = saturate(dot(n, toLight) + ToonShift);

        if (lambert <= 0.0 || fade <= 0.0)
            continue;

        float shaded = Tone(lambert * ShadowAt(light, world, worldDx, worldDy, n, lambert));
        float3 received = light.Color.rgb * fade;

        sum += received * shaded;

        if (Gloss > 0.0)
        {
            float3 halfway = normalize(toLight + toEye);
            float normalization = (GlossPower + 8.0) / 8.0;

            shine += received * shaded * normalization * pow(saturate(dot(n, halfway)), GlossPower);
        }
    }
}

static const float SurfacePi = 3.14159265;

float3 Schlick(float3 f0, float cosine)
{
    float rest = 1.0 - saturate(cosine);
    float rest2 = rest * rest;

    return f0 + (1.0 - f0) * rest2 * rest2 * rest;
}

float3 Reflectance(float3 f0, float roughness, float facing)
{
    float4 r = roughness * float4(-1.0, -0.0275, -0.572, 0.022) + float4(1.0, 0.0425, 1.04, -0.04);
    float a = min(r.x * r.x, exp2(-9.28 * facing)) * r.x + r.y;
    float2 scale = float2(-1.04, 1.04) * a + r.zw;

    return f0 * scale.x + scale.y;
}

float3 Specular(float3 n, float3 toLight, float3 toEye, float3 f0, float roughness)
{
    float3 halfway = normalize(toLight + toEye);
    float facing = max(dot(n, toEye), 1e-4);
    float lit = saturate(dot(n, toLight));
    float peak = saturate(dot(n, halfway));
    float alpha = max(roughness * roughness, 0.002);
    float alpha2 = alpha * alpha;
    float spread = peak * peak * (alpha2 - 1.0) + 1.0;
    float spot = alpha2 / (SurfacePi * spread * spread);
    float k = (roughness + 1.0) * (roughness + 1.0) / 8.0;
    float hidden = facing / (facing * (1.0 - k) + k) * (lit / (lit * (1.0 - k) + k));

    return Schlick(f0, dot(toEye, halfway)) * (SurfacePi * spot * hidden / (4.0 * facing));
}

static const float ShadowRamp = 0.33;

void GatherSurface(
    float3 n,
    float3 world,
    float3 worldDx,
    float3 worldDy,
    float3 toEye,
    float3 f0,
    float roughness,
    float2 ramp,
    out float3 sum,
    out float3 shine,
    out float3 full)
{
    sum = float3(0.0, 0.0, 0.0);
    shine = float3(0.0, 0.0, 0.0);
    full = float3(0.0, 0.0, 0.0);

    int count = (int)LightCount;
    float2 edge = max(ramp, float2(0.0, ShadowRamp));

    for (int i = 0; i < count; i++)
    {
        Light light = Lights[i];

        float3 toLight = light.Vector.xyz;
        float fade = 1.0;

        if (light.Vector.w > 0.5)
            fade = LightFalloff(light, world, toLight);

        float facing = dot(n, toLight) + ToonShift;
        float level = saturate((facing - edge.x) / (edge.y - edge.x));
        float3 received = light.Color.rgb * fade;

        full += received;

        if (level <= 0.0 || fade <= 0.0)
            continue;

        float shadow = ShadowAt(light, world, worldDx, worldDy, n, saturate(facing));

        sum += received * Tone(level * shadow);
        shine += received * shadow * Specular(n, toLight, toEye, f0, roughness);
    }
}

#ifdef YMM43D_DEPTH_ONLY
float3 ApplyLight(float3 color, float3 normal, float3 world, float4 position)
{
    return color;
}

float3 ApplyLight(float3 color, float3 normal, float3 world)
{
    return color;
}

float3 ApplyFog(float3 color, float3 world)
{
    return color;
}
#else
float3 ShadeLight(float3 color, float3 normal, float3 world, float shade)
{
    float3 worldDx = ddx(world);
    float3 worldDy = ddy(world);

    if (Unlit > 0.5 || dot(normal, normal) < 1e-8)
        return color;

    float3 toEye;
    float3 n = FaceCamera(normal, world, toEye);

    float3 sum;
    float3 shine;
    GatherLight(n, world, worldDx, worldDy, toEye, sum, shine);

    return color * (AmbientOf(n) * shade + sum) + shine * Gloss;
}

float3 ApplyLight(float3 color, float3 normal, float3 world, float4 position)
{
    return ShadeLight(color, normal, world, OcclusionAt(position));
}

float3 ApplyLight(float3 color, float3 normal, float3 world)
{
    return ShadeLight(color, normal, world, 1.0);
}

static const float FogClear = 3.0;
static const float FogForward = 0.4;
static const float FogLimit = 80.0;
static const int FogSteps = 8;

float FogThickAt(float height)
{
    return FogThickness > 0.0 ? exp(clamp((FogBase - height) / FogThickness, -FogLimit, FogLimit)) : 1.0;
}

float FogDepth(float3 eye, float3 look, float from, float to)
{
    float span = max(to - from, 0.0);
    float climb = FogThickness > 0.0 ? look.y / FogThickness : 0.0;
    float atEye = FogThickAt(eye.y);
    float level = atEye * exp(clamp(-climb * (from + to) * 0.5, -FogLimit, FogLimit)) * span;
    float sloped = atEye * (exp(clamp(-climb * from, -FogLimit, FogLimit)) - exp(clamp(-climb * to, -FogLimit, FogLimit))) / (abs(climb) > 1e-9 ? climb : 1.0);

    return abs(climb) * span < 1e-3 ? level : sloped;
}

float FogPhase(float aligned)
{
    float gg = FogForward * FogForward;
    float under = max(1.0 + gg - 2.0 * FogForward * aligned, 1e-4);

    return (1.0 - gg) / (under * sqrt(under));
}

float3 FogLight(float3 eye, float3 look, float distance, float sigma, float haze)
{
    float3 sum = float3(0.0, 0.0, 0.0);
    int count = (int)LightCount;

    for (int i = 0; i < count; i++)
    {
        Light light = Lights[i];

        if (light.Vector.w < 0.5)
        {
            sum += light.Color.rgb * FogPhase(dot(look, light.Vector.xyz)) * haze;
            continue;
        }

        float3 offset = light.Vector.xyz - eye;
        float middle = dot(offset, look);
        float miss = dot(offset, offset) - middle * middle;
        float reach = light.Color.a;

        if (miss >= reach * reach)
            continue;

        float chord = sqrt(reach * reach - miss);
        float from = max(middle - chord, FogStart);
        float to = min(middle + chord, distance);

        if (to <= from)
            continue;

        float step = (to - from) / FogSteps;
        float gathered = 0.0;

        for (int s = 0; s < FogSteps; s++)
        {
            float along = from + step * (s + 0.5);
            float3 at = eye + look * along;
            float3 toLight = look;
            float fade = LightFalloff(light, at, toLight);

            gathered += fade * FogThickAt(at.y) * exp(-sigma * FogDepth(eye, look, FogStart, along)) * FogPhase(dot(look, toLight));
        }

        sum += light.Color.rgb * gathered * sigma * step;
    }

    return sum;
}

float3 Fogged(float3 color, float3 eye, float3 look, float distance)
{
    float sigma = FogClear / max(FogEnd - FogStart, 1e-3);
    float haze = 1.0 - exp(-sigma * FogDepth(eye, look, FogStart, distance));
    float3 result = lerp(color, FogColor.rgb, haze * FogColor.a);

    if (FogGlow > 0.0 && FogColor.a > 0.0)
        result += FogLight(eye, look, distance, sigma, haze) * FogGlow * FogColor.a;

    return result;
}

float3 ApplyFog(float3 color, float3 world)
{
    float3 offset = world - CameraPosition.xyz;
    float distance = length(offset);

    return Fogged(color, CameraPosition.xyz, distance > 1e-6 ? offset / distance : float3(0.0, 0.0, 1.0), distance);
}
#endif

#endif
