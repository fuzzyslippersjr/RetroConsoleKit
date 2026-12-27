#ifndef RETRO_CONSOLE_FORWARD_INCLUDED
#define RETRO_CONSOLE_FORWARD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    half4  color      : COLOR;
    float2 uv         : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 affineUV   : TEXCOORD1;
    half4  color      : TEXCOORD2;
    half3  mainLight  : TEXCOORD3; // directional light, still to be multiplied by its shadow
    half4  otherLight : TEXCOORD4; // rgb: ambient + additional lights, a: fog factor
    float3 positionWS : TEXCOORD5;
    half3  normalWS   : TEXCOORD6;
    float2 envUV      : TEXCOORD7;
#if defined(LIGHTMAP_ON)
    float2 lightmapUV : TEXCOORD8;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings RetroForwardVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    half3 normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
    output.positionCS = RetroSnap(TransformWorldToHClip(positionWS));
    output.positionWS = positionWS;
    output.normalWS = normalWS;
    output.color = input.color;

    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.affineUV = RetroPackAffine(output.uv, output.positionCS.w);

    // Gouraud lighting: evaluated per vertex, exactly like the era.
    Light mainLight = GetMainLight();
    output.mainLight = mainLight.color * (mainLight.distanceAttenuation * saturate(dot(normalWS, mainLight.direction)));

    half3 other = half3(0, 0, 0);
#if !defined(LIGHTMAP_ON)
    other += max(half3(0, 0, 0), SampleSH(normalWS));
#endif
#if (defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)) && !USE_FORWARD_PLUS
    uint lightCount = GetAdditionalLightsCount();
    for (uint i = 0u; i < lightCount; ++i)
    {
        Light light = GetAdditionalLight(i, positionWS);
        other += light.color * (light.distanceAttenuation * saturate(dot(normalWS, light.direction)));
    }
#endif
    output.otherLight = half4(other, ComputeFogFactor(output.positionCS.z));

    // Sphere-mapped reflection: the fake chrome used on 64-bit era "metal".
    float3 normalVS = TransformWorldToViewDir(normalWS, true);
    output.envUV = normalVS.xy * 0.49 + 0.5;

#if defined(LIGHTMAP_ON)
    output.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
#endif
    return output;
}

half RetroMainShadow(float3 positionWS, float4 positionCS)
{
#if defined(_RECEIVE_SHADOWS_OFF)
    return 1.0;
#elif defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    return SampleScreenSpaceShadowmap(float4(GetNormalizedScreenSpaceUV(positionCS), 0.0, 1.0));
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS));
    return lerp(shadow, half(1.0), GetMainLightShadowFade(positionWS));
#else
    return 1.0;
#endif
}

half4 RetroForwardFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    float2 uv = RetroResolveUV(input.uv, input.affineUV);
    half4 base = RetroBaseColor(uv, input.color);

#if defined(_ALPHATEST_ON)
    clip(base.a - _Cutoff);
#endif

    half3 lighting = input.mainLight * RetroMainShadow(input.positionWS, input.positionCS) + input.otherLight.rgb;

#if defined(LIGHTMAP_ON)
    lighting += SampleLightmap(input.lightmapUV, input.normalWS);
#endif

    // Clustered light lists only exist per pixel, so Forward+ pays for additional lights here.
#if defined(_ADDITIONAL_LIGHTS) && USE_FORWARD_PLUS
    {
        InputData inputData = (InputData)0;
        inputData.positionWS = input.positionWS;
        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
        half3 normalWS = normalize(input.normalWS);

        for (uint dirIndex = 0u; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
        {
            Light light = GetAdditionalLight(dirIndex, input.positionWS);
            lighting += light.color * (light.distanceAttenuation * saturate(dot(normalWS, light.direction)));
        }

        uint pixelLightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(pixelLightCount)
            Light light = GetAdditionalLight(lightIndex, input.positionWS);
            lighting += light.color * (light.distanceAttenuation * saturate(dot(normalWS, light.direction)));
        LIGHT_LOOP_END
    }
#endif

    half3 color = base.rgb * lerp(lighting, half3(1, 1, 1), _Unlit);

#if defined(_ENVMAP_ON)
    half3 env = SAMPLE_TEXTURE2D(_EnvMap, sampler_EnvMap, input.envUV).rgb * _EnvColor.rgb;
    color = lerp(color, env, _EnvStrength);
#endif

#if defined(_EMISSION)
    color += RetroSampleTexture(TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap), uv, _EmissionMap_TexelSize).rgb * _EmissionColor.rgb;
#endif

#if defined(_ADDITIVE_ON)
    // Additive surfaces fade to black in fog, not to the fog colour.
    color = MixFogColor(color, half3(0, 0, 0), input.otherLight.a);
#else
    color = MixFog(color, input.otherLight.a);
#endif
    return half4(color, _Surface > 0.5 ? base.a : 1.0);
}

#endif
