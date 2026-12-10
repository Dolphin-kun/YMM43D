#include "Extrusion.hlsli"

Texture2D    txDiffuse : register(t0);
SamplerState samLinear : register(s0);

static const int TypeImage = 0;
static const int StepCount = 128;
static const int RefineCount = 10;
static const float AlphaThreshold = 0.5;
static const float FaceEpsilon = 0.005;

struct PS_OUTPUT
{
    float4 Color : SV_Target;
    float  Depth : SV_Depth;
};

float2 LocalToUV(float3 pos)
{
    return float2(pos.x + 0.5, -pos.y + 0.5);
}

float SampleAlpha(float2 uv)
{
    return txDiffuse.SampleLevel(samLinear, uv, 0).a;
}

float3 Shade3D(float3 color, float3 localNormal, float3 worldPos, float4 position)
{
    float3 normal = mul(float4(localNormal, 0.0), NormalMatrix).xyz;

    return ApplyFog(ApplyLight(color, normal, worldPos, position), worldPos);
}

PS_OUTPUT main(PS_INPUT input)
{
    PS_OUTPUT output;

    float3 rayOrigin = CameraLocalPos;
    float3 rayDir = normalize(input.LocalPos - CameraLocalPos);

    float3 invDir = 1.0 / rayDir;
    float3 t0 = (float3(-0.5, -0.5, 0.0) - rayOrigin) * invDir;
    float3 t1 = (float3( 0.5,  0.5, 1.0) - rayOrigin) * invDir;
    float3 tMin = min(t0, t1);
    float3 tMax = max(t0, t1);

    float tNear = max(max(tMin.x, tMin.y), tMin.z);
    float tFar  = min(min(tMax.x, tMax.y), tMax.z);
    if (tNear > tFar || tFar < 0.0) discard;

    float noise = frac(sin(dot(input.Position.xy, float2(12.9898, 78.233))) * 43758.5453);
    float stepSize = (tFar - tNear) / StepCount;
    float t = max(tNear, 0.0) + stepSize * noise;

    float hitT = -1.0;
    float3 hitPos = float3(0, 0, 0);
    float2 hitUV = float2(0, 0);

    for (int i = 0; i < StepCount; i++)
    {
        float3 pos = rayOrigin + rayDir * t;
        if (SampleAlpha(LocalToUV(pos)) > AlphaThreshold)
        {
            float low = max(tNear, t - stepSize);
            float high = t;
            for (int j = 0; j < RefineCount; j++)
            {
                float mid = (low + high) * 0.5;
                if (SampleAlpha(LocalToUV(rayOrigin + rayDir * mid)) > AlphaThreshold)
                    high = mid;
                else
                    low = mid;
            }
            hitT = high;
            hitPos = rayOrigin + rayDir * hitT;
            hitUV = LocalToUV(hitPos);
            break;
        }
        t += stepSize;
    }

    if (hitT < 0.0) discard;

    float4 clipPos = mul(float4(hitPos, 1.0), WorldViewProjection);
    output.Depth = clipPos.z / clipPos.w;

    float3 worldPos = mul(float4(hitPos, 1.0), World).xyz;

    bool isFrontFace = abs(hitPos.z - 0.0) < FaceEpsilon;
    bool isBackFace  = abs(hitPos.z - 1.0) < FaceEpsilon;

    if (isFrontFace || isBackFace)
    {
        float4 texColor = Unpremultiply(txDiffuse.SampleLevel(samLinear, hitUV, 0));
        float3 faceNormal = float3(0.0, 0.0, isFrontFace ? -1.0 : 1.0);

        output.Color = float4(
            Shade3D(texColor.rgb, faceNormal, worldPos, input.Position), texColor.a * Opacity);
        return output;
    }

    float eps = 0.01;
    float right = SampleAlpha(hitUV + float2(eps, 0));
    float left  = SampleAlpha(hitUV - float2(eps, 0));
    float up    = SampleAlpha(hitUV + float2(0, eps));
    float down  = SampleAlpha(hitUV - float2(0, eps));
    float3 sideNormal = normalize(float3(left - right, up - down, FaceEpsilon));

    float3 color = ExtrusionType == TypeImage
        ? Unpremultiply(txDiffuse.SampleLevel(samLinear, hitUV, 0)).rgb
        : SideColor.rgb;

    output.Color = float4(Shade3D(color, sideNormal, worldPos, input.Position), Opacity);
    return output;
}
