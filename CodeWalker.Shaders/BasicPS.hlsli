#include "Shadowmap.hlsli"

Texture2D<float4> Colourmap : register(t0);
Texture2D<float4> Bumpmap : register(t2);
Texture2D<float4> Specmap : register(t3);
Texture2D<float4> Detailmap : register(t4);
Texture2D<float4> Colourmap2 : register(t5);
Texture2D<float4> TintPalette : register(t6);
Texture2D<float4> EnvironmentMap2D : register(t7);
TextureCube<float4> EnvironmentCube : register(t8);
SamplerState TextureSS : register(s0);
SamplerState EnvMapSS : register(s2);


cbuffer PSSceneVars : register(b0)
{
    ShaderGlobalLightParams GlobalLights;
    uint EnableShadows;
    uint RenderMode;//0=default, 1=normals, 2=tangents, 3=colours, 4=texcoords, 5=diffuse, 6=normalmap, 7=spec, 8=direct
    uint RenderModeIndex;
    uint RenderSamplerCoord;
}
cbuffer PSGeomVars : register(b2)
{
    uint EnableTexture;//1+=diffuse1, 2+=diffuse2
    uint EnableTint;//1=default, 2=weapons (use diffuse.a for tint lookup)
    uint EnableNormalMap;
    uint EnableSpecMap;
    uint EnableDetailMap;
    uint IsDecal;
    uint IsEmissive;
    uint IsDistMap;
    float bumpiness;
    float AlphaScale;
    float HardAlphaBlend;
    float useTessellation;
    float4 detailSettings;
    float3 specMapIntMask;
    float specularIntensityMult;
    float specularFalloffMult;
    float specularFresnel;
    float wetnessMultiplier;
    uint SpecOnly;
	float4 TextureAlphaMask;
    uint EnableEnvMap;//0=off, 1=2D GTA spherical, 2=TextureCube, 3=2D equirectangular pano
    float ReflectivePower;
    uint EnvMapMode;//0=standard, 1=glass, 2=mirror
    float EnvMapGloss;//0=sharp mip0, 1=rough max mip
}

float3 SampleEnvironmentReflection(float3 incident, float3 norm, uint enableEnvMap, float reflectivePower, uint envMapMode, float envMapGloss, float specMask, float specFresnel, float3 lightDirColour, float3 lightDirAmbColour)
{
    if (enableEnvMap == 0 || reflectivePower <= 0.0) return 0;

    float3 refl = normalize(reflect(incident, norm));
    float3 envCol = 0;

    if (enableEnvMap == 1)
    {
        // GTA V reflect.sps / normal_spec_reflect.sps 2D env mapping: (refl.xz + 1) * -0.5
        float2 envUV = (refl.xz + 1.0) * -0.5;
        envCol = EnvironmentMap2D.Sample(TextureSS, envUV).rgb;
    }
    else if (enableEnvMap == 2)
    {
        // GTA V cubemap_reflect.sps / normal_spec_cubemap_reflect.sps: Z-up -> D3D Y-up via .xzy
        float3 cubeDir = refl.xzy;
        float mip = saturate(envMapGloss) * 5.0;
        envCol = EnvironmentCube.SampleLevel(EnvMapSS, cubeDir, mip).rgb;
    }
    else if (enableEnvMap == 3)
    {
        // 2D panoramic environment map (e.g. pana_chrome_em)
        const float INV_TWO_PI = 0.159154943;
        const float INV_PI = 0.318309886;
        float u = atan2(refl.y, refl.x) * INV_TWO_PI + 0.5;
        float v = acos(clamp(refl.z, -1.0, 1.0)) * INV_PI;
        envCol = EnvironmentMap2D.Sample(EnvMapSS, float2(u, v)).rgb;
    }

    float ndotv = saturate(dot(norm, -incident));
    float fBase = saturate(specFresnel > 0.001 ? specFresnel : 0.75);
    float f0 = (envMapMode == 2) ? 0.92 : ((envMapMode == 1) ? 0.15 : lerp(0.12, 0.75, fBase));
    float fresnel = f0 + (1.0 - f0) * pow(1.0 - ndotv, 4.0);

    float lightScale = clamp(max(max(lightDirAmbColour.r, lightDirAmbColour.g), lightDirAmbColour.b) * 1.4, 0.35, 3.0);
    float intensity = reflectivePower * specMask * fresnel * lightScale;
    return envCol * intensity;
}


struct VS_OUTPUT
{
    float4 Position  : SV_POSITION;
    float3 Normal    : NORMAL;
    float2 Texcoord0 : TEXCOORD0;
    float2 Texcoord1 : TEXCOORD1;
    float2 Texcoord2 : TEXCOORD2;
    float4 Shadows   : TEXCOORD3;
    float4 LightShadow : TEXCOORD4;
    float4 Colour0   : COLOR0;
    float4 Colour1   : COLOR1;
    float4 Tint      : COLOR2;
    float4 Tangent   : TEXCOORD5;
    float4 Bitangent : TEXCOORD6;
    float3 CamRelPos : TEXCOORD7;
};

struct PS_OUTPUT
{
    float4 Diffuse : SV_Target0;
    float4 Normal : SV_Target1;
    float4 Specular : SV_Target2;
    float4 Irradiance : SV_Target3;
};



