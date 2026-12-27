namespace FuzzySlippers.RetroConsole
{
    public enum RetroConsoleLook { Psx, PsxHorror, N64 }

    public enum RetroDisplayLook { CleanPixels, ConsumerTv, ArcadeMonitor, VhsTape }

    /// <summary>
    /// Ready-made looks. The console and the television are separate choices, so any two can be combined.
    /// </summary>
    public static class RetroPresets
    {
        public static void Apply(RetroConsoleVolume v, RetroConsoleLook look)
        {
            v.active = true;
            v.enable.Override(true);
            v.verticalResolution.Override(240);
            v.colorDepth.Override(RetroColorDepth.Bits15);

            switch (look)
            {
                case RetroConsoleLook.Psx:
                    v.smoothEdges.Override(false);
                    v.dithering.Override(1f);
                    v.saturation.Override(1.05f);
                    v.brightness.Override(1.05f);
                    v.vertexJitter.Override(1f);
                    v.textureWarp.Override(1f);
                    v.textureFilter.Override(RetroTextureFilter.Nearest);
                    v.maxTextureSize.Override(128);
                    break;

                case RetroConsoleLook.PsxHorror:
                    v.smoothEdges.Override(false);
                    v.dithering.Override(1f);
                    v.saturation.Override(0.7f);
                    v.brightness.Override(1f);
                    v.vertexJitter.Override(1.5f);
                    v.textureWarp.Override(1f);
                    v.textureFilter.Override(RetroTextureFilter.Nearest);
                    v.maxTextureSize.Override(64);
                    break;

                case RetroConsoleLook.N64:
                    v.smoothEdges.Override(true);
                    v.dithering.Override(0.35f);
                    v.saturation.Override(1.15f);
                    v.brightness.Override(1.05f);
                    v.vertexJitter.Override(0f);
                    v.textureWarp.Override(0f);
                    v.textureFilter.Override(RetroTextureFilter.ThreePoint);
                    v.maxTextureSize.Override(32);
                    break;
            }
        }

        public static void Apply(RetroConsoleVolume v, RetroDisplayLook look)
        {
            // Start from a perfect screen, then age it.
            v.curvature.Override(0f);
            v.scanlines.Override(0f);
            v.mask.Override(RetroMask.None);
            v.maskStrength.Override(0f);
            v.colorBleed.Override(0f);
            v.softness.Override(0f);
            v.glow.Override(0f);
            v.noise.Override(0f);
            v.vignette.Override(0f);
            v.vhsWear.Override(0f);
            v.interlaceFlicker.Override(0f);

            switch (look)
            {
                case RetroDisplayLook.ConsumerTv:
                    v.curvature.Override(0.3f);
                    v.scanlines.Override(0.55f);
                    v.mask.Override(RetroMask.SlotMask);
                    v.maskStrength.Override(0.3f);
                    v.colorBleed.Override(0.5f);
                    v.softness.Override(0.6f);
                    v.glow.Override(0.15f);
                    v.noise.Override(0.08f);
                    v.vignette.Override(0.35f);
                    break;

                case RetroDisplayLook.ArcadeMonitor:
                    v.curvature.Override(0.12f);
                    v.scanlines.Override(0.85f);
                    v.mask.Override(RetroMask.ApertureGrille);
                    v.maskStrength.Override(0.35f);
                    v.softness.Override(0.25f);
                    v.glow.Override(0.2f);
                    v.vignette.Override(0.15f);
                    break;

                case RetroDisplayLook.VhsTape:
                    v.curvature.Override(0.2f);
                    v.scanlines.Override(0.3f);
                    v.colorBleed.Override(1f);
                    v.softness.Override(1.2f);
                    v.glow.Override(0.2f);
                    v.noise.Override(0.35f);
                    v.vignette.Override(0.4f);
                    v.vhsWear.Override(0.6f);
                    break;
            }
        }
    }
}
