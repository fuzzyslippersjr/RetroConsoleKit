using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FuzzySlippers.RetroConsole
{
    public enum RetroAspect
    {
        [Tooltip("Fill the whole screen.")] MatchScreen,
        [Tooltip("4:3 picture with black bars at the sides.")] Force4x3
    }

    public enum RetroColorDepth
    {
        [InspectorName("12-bit (4096 colours)")] Bits12,
        [InspectorName("15-bit (PSX / N64)")] Bits15,
        [InspectorName("16-bit (65536 colours)")] Bits16,
        [InspectorName("24-bit (no reduction)")] Bits24
    }

    public enum RetroTextureFilter
    {
        [InspectorName("Off (Unity default)")] Off = 0,
        [InspectorName("Nearest (PSX)")] Nearest = 1,
        [InspectorName("Three Point (N64)")] ThreePoint = 2,
        [InspectorName("Smooth")] Smooth = 3
    }

    public enum RetroMask { None, ApertureGrille, SlotMask, DotMask }

    [Serializable] public sealed class RetroAspectParameter : VolumeParameter<RetroAspect>
    {
        public RetroAspectParameter(RetroAspect value, bool overrideState = false) : base(value, overrideState) { }
    }

    [Serializable] public sealed class RetroColorDepthParameter : VolumeParameter<RetroColorDepth>
    {
        public RetroColorDepthParameter(RetroColorDepth value, bool overrideState = false) : base(value, overrideState) { }
    }

    [Serializable] public sealed class RetroTextureFilterParameter : VolumeParameter<RetroTextureFilter>
    {
        public RetroTextureFilterParameter(RetroTextureFilter value, bool overrideState = false) : base(value, overrideState) { }
    }

    [Serializable] public sealed class RetroMaskParameter : VolumeParameter<RetroMask>
    {
        public RetroMaskParameter(RetroMask value, bool overrideState = false) : base(value, overrideState) { }
    }

    /// <summary>
    /// Every setting of the kit. Lives on a Volume, so it can be global, local to a room, or blended.
    /// </summary>
    [Serializable, VolumeComponentMenu("Retro Console Kit/Retro Console")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class RetroConsoleVolume : VolumeComponent, IPostProcessComponent
    {
        [Tooltip("Master switch.")]
        public BoolParameter enable = new BoolParameter(false);

        [Header("Console picture")]
        [Tooltip("Height of the picture in pixels. Most PSX and N64 games ran at 240.")]
        public ClampedIntParameter verticalResolution = new ClampedIntParameter(240, 96, 720);
        public RetroAspectParameter aspect = new RetroAspectParameter(RetroAspect.MatchScreen);
        [Tooltip("Averages four samples per pixel. Off gives hard PSX edges, on gives the softer N64 edges.")]
        public BoolParameter smoothEdges = new BoolParameter(false);
        public RetroColorDepthParameter colorDepth = new RetroColorDepthParameter(RetroColorDepth.Bits24);
        [Tooltip("The PSX crosshatch pattern that hides colour banding.")]
        public ClampedFloatParameter dithering = new ClampedFloatParameter(0f, 0f, 1f);
        public ClampedFloatParameter saturation = new ClampedFloatParameter(1f, 0f, 2f);
        public ClampedFloatParameter brightness = new ClampedFloatParameter(1f, 0.5f, 2f);

        [Header("3D hardware (needs Retro Lit materials)")]
        [Tooltip("How many pixels vertices jump at a time. 0 is off, 1 is accurate, higher is exaggerated.")]
        public ClampedFloatParameter vertexJitter = new ClampedFloatParameter(0f, 0f, 8f);
        [Tooltip("Textures bend and swim on large polygons, because there was no perspective correction.")]
        public ClampedFloatParameter textureWarp = new ClampedFloatParameter(0f, 0f, 1f);
        public RetroTextureFilterParameter textureFilter = new RetroTextureFilterParameter(RetroTextureFilter.Off);
        [Tooltip("Longest side of every texture, in texels. 0 is unlimited. Your import settings are not changed.")]
        public ClampedIntParameter maxTextureSize = new ClampedIntParameter(0, 0, 512);

        [Header("Television")]
        public ClampedFloatParameter curvature = new ClampedFloatParameter(0f, 0f, 1f);
        [Tooltip("Needs at least two screen pixels per console line, and fades out below that.")]
        public ClampedFloatParameter scanlines = new ClampedFloatParameter(0f, 0f, 1f);
        public RetroMaskParameter mask = new RetroMaskParameter(RetroMask.None);
        public ClampedFloatParameter maskStrength = new ClampedFloatParameter(0f, 0f, 1f);
        [Tooltip("Colour smearing sideways, as over a composite video cable.")]
        public ClampedFloatParameter colorBleed = new ClampedFloatParameter(0f, 0f, 1f);
        [Tooltip("Horizontal blur in console pixels.")]
        public ClampedFloatParameter softness = new ClampedFloatParameter(0f, 0f, 1.5f);
        public ClampedFloatParameter glow = new ClampedFloatParameter(0f, 0f, 1f);
        public ClampedFloatParameter noise = new ClampedFloatParameter(0f, 0f, 1f);
        public ClampedFloatParameter vignette = new ClampedFloatParameter(0f, 0f, 1f);
        [Tooltip("Wobbling lines, tracking errors and tape noise.")]
        public ClampedFloatParameter vhsWear = new ClampedFloatParameter(0f, 0f, 1f);
        [Tooltip("Rapid line flicker. Every built-in look leaves this off: flicker can be uncomfortable, or unsafe for " +
                 "photosensitive players. If you use it, give players a way to turn it off.")]
        public ClampedFloatParameter interlaceFlicker = new ClampedFloatParameter(0f, 0f, 1f);

        public bool IsActive() => active && enable.value;

        /// <summary>Size of the console framebuffer for a given screen.</summary>
        public Vector2Int GetConsoleResolution(int screenWidth, int screenHeight)
        {
            // Never render above the real resolution: that would only cost memory.
            int height = Mathf.Clamp(verticalResolution.value, 16, Mathf.Max(16, screenHeight));
            Vector4 rect = GetPictureRect(screenWidth, screenHeight);
            float pictureAspect = (screenWidth * rect.x) / Mathf.Max(1f, screenHeight * rect.y);
            int width = Mathf.Max(16, Mathf.RoundToInt(height * pictureAspect / 2f) * 2);
            return new Vector2Int(width, height);
        }

        /// <summary>Part of the screen the picture covers: xy size, zw offset, in 0..1.</summary>
        public Vector4 GetPictureRect(int screenWidth, int screenHeight)
        {
            if (aspect.value == RetroAspect.MatchScreen)
                return new Vector4(1f, 1f, 0f, 0f);

            const float target = 4f / 3f;
            float screen = screenWidth / (float)Mathf.Max(1, screenHeight);
            float x = Mathf.Min(1f, target / screen);
            float y = Mathf.Min(1f, screen / target);
            return new Vector4(x, y, (1f - x) * 0.5f, (1f - y) * 0.5f);
        }
    }
}
