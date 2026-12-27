Shader "Hidden/Retro Console Kit/Post"
{
    HLSLINCLUDE
    #pragma target 3.0
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    float4 _RetroLowRes;  // console resolution: w, h, 1/w, 1/h
    float4 _RetroOutput;  // final resolution:   w, h, 1/w, 1/h
    float4 _RetroRect;    // part of the screen the picture covers: xy size, zw offset
    float4 _RetroColor;   // bits r, g, b, dither strength
    float4 _RetroGrade;   // smooth downsample, saturation, brightness, unused
    float4 _RetroCrtA;    // curvature, scanlines, mask strength, mask type
    float4 _RetroCrtB;    // colour bleed, softness (px), noise, vignette
    float4 _RetroCrtC;    // glow, interlace, vhs wear, unused
    float4 _RetroTime;    // seconds, frame parity

    float3 ToGamma(float3 c)
    {
    #ifdef UNITY_COLORSPACE_GAMMA
        return c;
    #else
        return LinearToSRGB(max(c, 0.0));
    #endif
    }

    float3 ToWorking(float3 c)
    {
    #ifdef UNITY_COLORSPACE_GAMMA
        return c;
    #else
        return SRGBToLinear(max(c, 0.0));
    #endif
    }

    float RetroHash(float2 p)
    {
        float3 p3 = frac(p.xyx * 0.1031);
        p3 += dot(p3, p3.yzx + 33.33);
        return frac((p3.x + p3.y) * p3.z);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        // Full resolution frame -> console framebuffer.
        Pass
        {
            Name "Console Framebuffer"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment ConsoleFragment

            // The PlayStation GPU's ordered dither offsets, in 8-bit colour units.
            static const float kDither[16] =
            {
                -4.0,  0.0, -3.0,  1.0,
                 2.0, -2.0,  3.0, -1.0,
                -3.0,  1.0, -4.0,  0.0,
                 3.0, -1.0,  2.0, -2.0
            };

            float3 Source(float2 uv)
            {
                uv = uv * _RetroRect.xy + _RetroRect.zw;
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            }

            float4 ConsoleFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 pixel = floor(input.texcoord * _RetroLowRes.xy);
                float2 uv = (pixel + 0.5) * _RetroLowRes.zw;

                float3 color;
                if (_RetroGrade.x > 0.5)
                {
                    // Four taps per pixel: stands in for the N64's edge anti-aliasing.
                    float2 o = 0.25 * _RetroLowRes.zw;
                    color = 0.25 * (Source(uv + o) + Source(uv - o) + Source(uv + float2(o.x, -o.y)) + Source(uv + float2(-o.x, o.y)));
                }
                else
                {
                    color = Source(uv);
                }

                color = ToGamma(color);
                float luma = dot(color, float3(0.299, 0.587, 0.114));
                color = saturate(lerp(luma.xxx, color, _RetroGrade.y) * _RetroGrade.z);

                float3 levels = exp2(_RetroColor.xyz);
                float3 stepSize = 256.0 / levels;
                int index = (int)(fmod(pixel.y, 4.0) * 4.0 + fmod(pixel.x, 4.0));
                float3 value = color * 255.0 + kDither[index] * (stepSize / 8.0) * _RetroColor.w;
                // Truncates like the hardware did. The small bias hides float error at 24-bit.
                color = clamp(floor(value / stepSize + 0.01), 0.0, levels - 1.0) / (levels - 1.0);

                return float4(ToWorking(color), 1.0);
            }
            ENDHLSL
        }

        // Console framebuffer -> television.
        Pass
        {
            Name "Television"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment TelevisionFragment

            float3 Fetch(float2 pixel)
            {
                float2 uv = pixel * _RetroLowRes.zw;
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            }

            // Sharp nearest-neighbour upscale with one output pixel of smoothing, so pixels
            // keep an even size when the window is not a multiple of the console resolution.
            float SharpCoord(float p, float outputPerPixel)
            {
                float edge = floor(p) + 0.5;
                float d = p - edge;
                float slope = max(outputPerPixel, 1.0);
                float n = sign(d) * max(0.0, (abs(d) - 0.5) * slope + 0.5);
                return edge + clamp(n, -0.5, 0.5);
            }

            // One horizontal line of video. Brightness is sharp, colour is smeared, as on a composite cable.
            float3 Line(float x, float row, float outputPerPixel, float bleed)
            {
                float soft = _RetroCrtB.y;
                float y = floor(row) + 0.5;
                float sharpX = lerp(SharpCoord(x, outputPerPixel), x, saturate(soft));

                if (bleed <= 0.0 && soft <= 0.0)
                    return ToGamma(Fetch(float2(sharpX, y)));

                float3 center = ToGamma(Fetch(float2(sharpX, y)));
                float3 near1 = ToGamma(Fetch(float2(sharpX - soft, y)));
                float3 near2 = ToGamma(Fetch(float2(sharpX + soft, y)));
                float3 sharp = lerp(center, (near1 + near2) * 0.25 + center * 0.5, saturate(soft));
                if (bleed <= 0.0)
                    return sharp;

                // Colour lags to the right because the signal is drawn left to right.
                float spread = 1.0 + 2.5 * bleed;
                float3 chroma = center * 0.2;
                chroma += ToGamma(Fetch(float2(x - spread, y))) * 0.3;
                chroma += ToGamma(Fetch(float2(x - spread * 2.0, y))) * 0.25;
                chroma += ToGamma(Fetch(float2(x - spread * 3.0, y))) * 0.1;
                chroma += ToGamma(Fetch(float2(x + spread, y))) * 0.15;
                float3 w = float3(0.299, 0.587, 0.114);
                float3 smeared = dot(sharp, w) + (chroma - dot(chroma, w));
                return max(lerp(sharp, smeared, saturate(bleed)), 0.0);
            }

            float3 PhosphorMask(float2 outputPixel, int type)
            {
                float column = outputPixel.x;
                if (type == 2) // slot mask: triads shift every other group of rows
                    column += fmod(floor(outputPixel.y / 3.0), 2.0) * 1.5;
                else if (type == 3) // dot mask
                    column += fmod(floor(outputPixel.y), 2.0) * 1.5;

                float t = fmod(column, 3.0);
                float3 mask = t < 1.0 ? float3(1, 0, 0) : (t < 2.0 ? float3(0, 1, 0) : float3(0, 0, 1));
                if (type == 2 && fmod(outputPixel.y, 3.0) < 1.0)
                    mask *= 0.5;
                return mask;
            }

            float4 TelevisionFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenUV = input.texcoord;
                float2 q = (screenUV - _RetroRect.zw) / _RetroRect.xy;
                float2 centered = q * 2.0 - 1.0;

                // Tube curvature. Overscan keeps the picture touching the middle of each edge.
                float curve = _RetroCrtA.x;
                centered *= 1.0 + curve * 0.25 * (centered.yx * centered.yx);
                q = centered * 0.5 + 0.5;

                float2 pixelsOnScreen = _RetroOutput.xy * _RetroRect.xy;
                float2 edge = (0.5 - abs(q - 0.5)) * pixelsOnScreen;
                float inside = curve > 0.0
                    ? smoothstep(0.0, 2.0, min(edge.x, edge.y))
                    : step(0.0, min(edge.x, edge.y));

                float time = _RetroTime.x;
                float vhs = _RetroCrtC.z;
                float bleed = _RetroCrtB.x;
                float noise = _RetroCrtB.z;
                float tear = 0.0;
                float2 p = q * _RetroLowRes.xy;

                if (vhs > 0.0)
                {
                    float fromBottom = q.y * _RetroLowRes.y;
                    float row = floor(p.y);
                    float tick = floor(time * 24.0);
                    // Every line starts at a slightly different time...
                    p.x += (RetroHash(float2(row, tick)) - 0.5) * 1.2 * vhs;
                    p.x += sin(q.y * 9.0 + time * 1.7) * 0.6 * vhs;
                    // ...a worn band crawls up the picture...
                    float band = frac(q.y - time * 0.07);
                    float bandMask = smoothstep(0.0, 0.03, band) * smoothstep(0.09, 0.05, band);
                    tear = bandMask * step(0.72, RetroHash(float2(floor(p.x * 0.12) + tick, row))) * vhs;
                    p.x += bandMask * 5.0 * vhs * (RetroHash(float2(row, tick + 7.0)) - 0.3);
                    // ...and the bottom lines skew where the tape heads switch.
                    float headSwitch = saturate(1.0 - fromBottom / 7.0);
                    p.x += headSwitch * headSwitch * 26.0 * vhs;
                }

                float2 outputPerPixel = pixelsOnScreen * _RetroLowRes.zw;
                // Scanlines need room: fade out below 2.5 screen pixels per line to avoid moire.
                float scan = _RetroCrtA.y * saturate(outputPerPixel.y - 1.5);
                float interlace = _RetroCrtC.y * (_RetroTime.y - 0.5) * 0.5;
                p.y += interlace;

                float3 color;
                if (scan > 0.0 || curve > 0.0 || _RetroCrtC.y > 0.0)
                {
                    float rowPos = p.y - 0.5;
                    float rowA = floor(rowPos);
                    float f = rowPos - rowA;
                    float3 a = Line(p.x, rowA + 0.5, outputPerPixel.x, bleed);
                    float3 b = Line(p.x, rowA + 1.5, outputPerPixel.x, bleed);
                    a = ToWorking(a);
                    b = ToWorking(b);

                    float s = saturate((f - 0.5) * max(outputPerPixel.y, 1.0) + 0.5);
                    float3 flat = lerp(a, b, s);

                    // Bright beams bloom wider than dark ones, so highlights nearly close the gaps.
                    float3 widthA = lerp(0.24, 0.36, saturate(sqrt(a)));
                    float3 widthB = lerp(0.24, 0.36, saturate(sqrt(b)));
                    float3 beams = a * exp(-(f * f) / (2.0 * widthA * widthA))
                                 + b * exp(-((1.0 - f) * (1.0 - f)) / (2.0 * widthB * widthB));
                    color = lerp(flat, beams * 1.25, scan);
                }
                else
                {
                    color = ToWorking(Line(p.x, SharpCoord(p.y, outputPerPixel.y), outputPerPixel.x, bleed));
                }

                if (_RetroCrtC.x > 0.0)
                {
                    float3 halo = 0.0;
                    halo += Fetch(p + float2( 2.5,  0.0)) + Fetch(p + float2(-2.5,  0.0));
                    halo += Fetch(p + float2( 0.0,  2.5)) + Fetch(p + float2( 0.0, -2.5));
                    halo += Fetch(p + float2( 3.5,  3.5)) + Fetch(p + float2(-3.5,  3.5));
                    halo += Fetch(p + float2( 3.5, -3.5)) + Fetch(p + float2(-3.5, -3.5));
                    color += halo * 0.125 * _RetroCrtC.x;
                }

                int maskType = (int)(_RetroCrtA.w + 0.5);
                if (maskType > 0)
                {
                    float3 mask = PhosphorMask(floor(screenUV * _RetroOutput.xy), maskType);
                    // Partly compensates for the light the mask blocks.
                    color *= lerp(1.0, mask * 2.4 + 0.2, _RetroCrtA.z);
                }

                if (noise > 0.0 || tear > 0.0)
                {
                    float grain = RetroHash(floor(p) + frac(floor(time * 30.0) * 0.137) * 911.0) - 0.5;
                    float3 g = ToGamma(color) + grain * noise * 0.35;
                    color = ToWorking(lerp(saturate(g), 0.85, saturate(tear)));
                }

                float2 v = centered * centered;
                color *= saturate(1.0 - _RetroCrtB.w * 0.45 * (v.x + v.y));
                return float4(color * inside, 1.0);
            }
            ENDHLSL
        }
    }
}
