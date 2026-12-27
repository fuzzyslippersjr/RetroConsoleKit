#ifndef RETRO_CONSOLE_COMMON_INCLUDED
#define RETRO_CONSOLE_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Set once per camera by RetroConsoleFeature. All zero when the effect is off,
// which makes every retro material fall back to clean, modern rendering.
float4 _RetroGeo; // xy: vertex snap grid (half grid resolution, 0 = off), z: affine warp 0..1, w: 1 when active
float4 _RetroTex; // x: filter (1 nearest, 2 three-point, 3 smooth), y: max texels on the longest side (0 = no limit)

TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
TEXTURE2D(_EmissionMap);  SAMPLER(sampler_EmissionMap);
TEXTURE2D(_EnvMap);       SAMPLER(sampler_EnvMap);

// Every pass must declare exactly this block or the SRP Batcher is disabled.
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseMap_TexelSize;
    float4 _EmissionMap_TexelSize;
    half4  _BaseColor;
    half4  _EmissionColor;
    half4  _EnvColor;
    half   _Cutoff;
    half   _EnvStrength;
    half   _VertexColor;
    half   _Unlit;
    half   _SnapStrength;
    half   _AffineStrength;
    half   _FilterOverride;
    half   _Surface;
CBUFFER_END

// Early 3D hardware had no sub-pixel vertex precision: corners land on whole pixels.
float4 RetroSnap(float4 positionCS)
{
    if (_RetroGeo.x > 0.0 && positionCS.w > 0.0)
    {
        float2 ndc = positionCS.xy / positionCS.w;
        float2 snapped = floor(ndc * _RetroGeo.xy + 0.5) / _RetroGeo.xy;
        positionCS.xy = lerp(ndc, snapped, _SnapStrength) * positionCS.w;
    }
    return positionCS;
}

// Affine mapping without the noperspective modifier, so it also works on GLES3 / WebGL.
// Interpolating (uv * w, w) and dividing afterwards cancels the perspective correction.
float3 RetroPackAffine(float2 uv, float w)
{
    return float3(uv * w, w);
}

float2 RetroResolveUV(float2 uv, float3 packedUV)
{
    float amount = _RetroGeo.z * _AffineStrength;
    float2 affineUV = packedUV.xy / max(packedUV.z, 1e-4);
    return lerp(uv, affineUV, amount);
}

half4 RetroSampleTexture(TEXTURE2D_PARAM(map, smp), float2 uv, float4 texelSize)
{
    // Derivatives must be taken outside of flow control.
    float2 dx = ddx(uv * texelSize.zw);
    float2 dy = ddy(uv * texelSize.zw);

    int filterMode = _FilterOverride > 0.5 ? (int)(_FilterOverride + 0.5) : (int)(_RetroTex.x + 0.5);
    if (filterMode == 0)
        return SAMPLE_TEXTURE2D_GRAD(map, smp, uv, dx * texelSize.xy, dy * texelSize.xy);

    // Pretend the texture is smaller than it is: pick the mip that fits the budget and
    // only ever read it at texel centres. Import settings stay untouched.
    float lod = 0.0;
    if (_RetroTex.y > 0.0)
        lod = max(0.0, ceil(log2(max(texelSize.z, texelSize.w) / _RetroTex.y) - 0.01));

    // The N64 mip-mapped, the PlayStation did not (hence its texture shimmer).
    if (filterMode != 1)
        lod = max(lod, floor(0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1.0))));

    lod = min(lod, floor(log2(max(texelSize.z, texelSize.w))));
    float2 size = max(floor(texelSize.zw / exp2(lod)), 1.0);

    if (filterMode == 1)
        return SAMPLE_TEXTURE2D_LOD(map, smp, (floor(uv * size) + 0.5) / size, lod);

    if (filterMode == 3)
        return SAMPLE_TEXTURE2D_LOD(map, smp, uv, lod);

    // Three-point filter: blends the 3 nearest texels as a triangle instead of 4 as a square.
    // This is what gives N64 textures their soft, slightly diamond-shaped smear.
    float2 p = uv * size - 0.5;
    float2 f = frac(p);
    float2 origin = (floor(p) + 0.5) / size;
    float2 texel = 1.0 / size;
    half4 c10 = SAMPLE_TEXTURE2D_LOD(map, smp, origin + float2(texel.x, 0.0), lod);
    half4 c01 = SAMPLE_TEXTURE2D_LOD(map, smp, origin + float2(0.0, texel.y), lod);
    if (f.x + f.y < 1.0)
    {
        half4 c00 = SAMPLE_TEXTURE2D_LOD(map, smp, origin, lod);
        return c00 + f.x * (c10 - c00) + f.y * (c01 - c00);
    }
    half4 c11 = SAMPLE_TEXTURE2D_LOD(map, smp, origin + texel, lod);
    return c11 + (1.0 - f.x) * (c01 - c11) + (1.0 - f.y) * (c10 - c11);
}

half4 RetroBaseColor(float2 uv, half4 vertexColor)
{
    half4 color = RetroSampleTexture(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uv, _BaseMap_TexelSize) * _BaseColor;
    return color * lerp(half4(1, 1, 1, 1), vertexColor, _VertexColor);
}

#endif
