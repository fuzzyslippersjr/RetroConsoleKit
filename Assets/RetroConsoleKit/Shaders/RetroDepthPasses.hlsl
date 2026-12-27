#ifndef RETRO_CONSOLE_DEPTH_INCLUDED
#define RETRO_CONSOLE_DEPTH_INCLUDED

#if defined(RETRO_SHADOW_PASS)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float3 _LightPosition;
#endif

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    half4  color      : COLOR;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 affineUV   : TEXCOORD1;
    half4  color      : TEXCOORD2;
    half3  normalWS   : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings RetroDepthVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

#if defined(RETRO_SHADOW_PASS)
    // Shadow maps are not snapped: the grid belongs to the screen, not to the light.
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        float3 lightDirectionWS = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
#else
    // Must match the forward pass exactly, or the depth prepass rejects the mesh.
    output.positionCS = RetroSnap(TransformWorldToHClip(positionWS));
#endif

    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.affineUV = RetroPackAffine(output.uv, output.positionCS.w);
    output.color = input.color;
    output.normalWS = half3(normalWS);
    return output;
}

half4 RetroDepthFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

#if defined(_ALPHATEST_ON)
    #if defined(RETRO_SHADOW_PASS)
        float2 uv = input.uv;
    #else
        float2 uv = RetroResolveUV(input.uv, input.affineUV);
    #endif
    clip(RetroBaseColor(uv, input.color).a - _Cutoff);
#endif

#if defined(RETRO_NORMALS_PASS)
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 octNormal = PackNormalOctQuadEncode(normalize(float3(input.normalWS)));
        return half4(PackFloat2To888(saturate(octNormal * 0.5 + 0.5)), 0.0);
    #else
        return half4(normalize(input.normalWS), 0.0);
    #endif
#else
    return input.positionCS.z;
#endif
}

#endif
