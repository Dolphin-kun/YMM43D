#ifndef YMM43D_REFLECTION3D_HLSLI
#define YMM43D_REFLECTION3D_HLSLI

#include "../../YMM43D/Shaders/Scene.hlsli"

cbuffer ReflectionConstants : register(b1)
{
    matrix PlaneInverse[3];
    matrix FaceViewProjection[6];
    matrix FaceInverse[6];
    float4 ViewportRect;
    float4 LookSettings;
    float4 ReflectOptions;
    float4 RippleSettings;
    float4 TintColor;
    float4 CubeCenter;
    float4 PlanarScale;
    float4 LocalEye;
    float4 Slots[16];
};

#define ViewportStart ViewportRect.xy
#define ViewportSize  ViewportRect.zw
#define Strength      LookSettings.x
#define FresnelRate   LookSettings.y
#define PlanarMip     LookSettings.z
#define CubeMip       LookSettings.w
#define ReachDistance ReflectOptions.x
#define HasMask       ReflectOptions.y
#define IsTwoSided    ReflectOptions.z
#define HasCube       ReflectOptions.w
#define RippleAmount  RippleSettings.x
#define RippleScale   RippleSettings.y
#define RipplePhase   RippleSettings.z

struct PS_IN
{
    float4 Pos : SV_POSITION;
    float3 World : TEXCOORD0;
    float3 Nrm : NORMAL;
    float3 Local : TEXCOORD1;
    nointerpolation float Plane : TEXCOORD2;
};

#endif
