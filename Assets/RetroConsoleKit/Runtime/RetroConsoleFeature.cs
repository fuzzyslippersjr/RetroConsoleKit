using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
// URP has an unrelated class with the same name, so this one needs an alias.
using BlitUtils = UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtils;

namespace FuzzySlippers.RetroConsole
{
    /// <summary>
    /// Draws the console picture and the television. Added to the URP renderer by the setup window.
    /// </summary>
    [DisallowMultipleRendererFeature("Retro Console Kit")]
    public sealed class RetroConsoleFeature : ScriptableRendererFeature
    {
        const string ShaderName = "Hidden/Retro Console Kit/Post";

        [Tooltip("Show the effect in the Scene view too.")]
        public bool showInSceneView = false;

        [SerializeField, HideInInspector] Shader postShader;

        Material material;
        GlobalsPass globalsPass;
        PicturePass picturePass;

        public override void Create()
        {
            CoreUtils.Destroy(material);
            material = null;

            // The shader sits in a Resources folder, so Shader.Find also works in builds.
            if (postShader == null)
                postShader = Shader.Find(ShaderName);
            if (postShader != null)
                material = CoreUtils.CreateEngineMaterial(postShader);

            globalsPass = new GlobalsPass { renderPassEvent = RenderPassEvent.BeforeRenderingPrePasses };
            picturePass = new PicturePass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing,
                requiresIntermediateTexture = true
            };
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType type = renderingData.cameraData.cameraType;
            RetroConsoleVolume volume = VolumeManager.instance.stack?.GetComponent<RetroConsoleVolume>();
            bool on = volume != null && volume.IsActive()
                      && (type == CameraType.Game || type == CameraType.VR || (type == CameraType.SceneView && showInSceneView));

            // Always enqueued: a camera without the effect must clear what the previous camera set.
            globalsPass.Setup(on ? volume : null);
            renderer.EnqueuePass(globalsPass);

            // With camera stacking only the last camera holds the finished picture.
            if (on && material != null && renderingData.cameraData.resolveFinalTarget)
            {
                picturePass.Setup(volume, material);
                renderer.EnqueuePass(picturePass);
            }
        }

        /// <summary>Hands the 3D hardware settings to the Retro Lit shader before anything is drawn.</summary>
        sealed class GlobalsPass : ScriptableRenderPass
        {
            static readonly int GeoId = Shader.PropertyToID("_RetroGeo");
            static readonly int TexId = Shader.PropertyToID("_RetroTex");

            RetroConsoleVolume volume;

            class PassData
            {
                public Vector4 geo;
                public Vector4 tex;
            }

            public void Setup(RetroConsoleVolume source) => volume = source;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                Vector4 geo = Vector4.zero;
                Vector4 tex = Vector4.zero;

                if (volume != null)
                {
                    var descriptor = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
                    Vector2Int resolution = volume.GetConsoleResolution(descriptor.width, descriptor.height);
                    Vector4 rect = volume.GetPictureRect(descriptor.width, descriptor.height);

                    // The grid spans the whole screen, the console picture may only cover part of it.
                    float jitter = volume.vertexJitter.value;
                    if (jitter > 0.01f)
                    {
                        geo.x = resolution.x / rect.x * 0.5f / jitter;
                        geo.y = resolution.y / rect.y * 0.5f / jitter;
                    }
                    geo.z = volume.textureWarp.value;
                    geo.w = 1f;
                    tex.x = (float)volume.textureFilter.value;
                    tex.y = volume.maxTextureSize.value;
                }

                using (var builder = renderGraph.AddUnsafePass<PassData>("Retro Console Globals", out var data))
                {
                    data.geo = geo;
                    data.tex = tex;
                    builder.AllowPassCulling(false);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (PassData d, UnsafeGraphContext context) =>
                    {
                        context.cmd.SetGlobalVector(GeoId, d.geo);
                        context.cmd.SetGlobalVector(TexId, d.tex);
                    });
                }
            }
        }

        /// <summary>Shrinks the finished frame to console resolution, then shows it on the television.</summary>
        sealed class PicturePass : ScriptableRenderPass
        {
            const int ConsolePass = 0;
            const int TelevisionPass = 1;

            static readonly int LowResId = Shader.PropertyToID("_RetroLowRes");
            static readonly int OutputId = Shader.PropertyToID("_RetroOutput");
            static readonly int RectId = Shader.PropertyToID("_RetroRect");
            static readonly int ColorId = Shader.PropertyToID("_RetroColor");
            static readonly int GradeId = Shader.PropertyToID("_RetroGrade");
            static readonly int CrtAId = Shader.PropertyToID("_RetroCrtA");
            static readonly int CrtBId = Shader.PropertyToID("_RetroCrtB");
            static readonly int CrtCId = Shader.PropertyToID("_RetroCrtC");
            static readonly int TimeId = Shader.PropertyToID("_RetroTime");

            RetroConsoleVolume volume;
            Material material;

            // One block per pass: cameras of different sizes share the material within a frame.
            // The render graph runs after recording, but always before the next camera records.
            readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

            public void Setup(RetroConsoleVolume source, Material postMaterial)
            {
                volume = source;
                material = postMaterial;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                    return; // Nothing to read back from. requiresIntermediateTexture normally prevents this.

                TextureHandle source = resources.activeColorTexture;
                TextureDesc full = renderGraph.GetTextureDesc(source);
                full.name = "_RetroTelevision";
                full.clearBuffer = false;
                full.msaaSamples = MSAASamples.None;
                full.filterMode = FilterMode.Bilinear;

                Vector2Int resolution = volume.GetConsoleResolution(full.width, full.height);
                TextureDesc low = full;
                low.name = "_RetroConsoleFramebuffer";
                low.width = resolution.x;
                low.height = resolution.y;
                low.useDynamicScale = false;

                WriteProperties(resolution, full.width, full.height);

                TextureHandle console = renderGraph.CreateTexture(low);
                TextureHandle television = renderGraph.CreateTexture(full);

                Blit(renderGraph, source, console, ConsolePass, "Retro Console Framebuffer");
                Blit(renderGraph, console, television, TelevisionPass, "Retro Television");

                // Later passes and the final blit continue with our texture. Saves copying it back.
                resources.cameraColor = television;
            }

            void Blit(RenderGraph renderGraph, TextureHandle from, TextureHandle to, int pass, string passName)
            {
                // The constructor that accepts a property block defaults to a quad mesh, which does not
                // fit the vertex shader in Blit.hlsl. This one draws the full screen triangle it expects.
                var parameters = new BlitUtils.BlitMaterialParameters(from, to, material, pass)
                {
                    propertyBlock = properties
                };
                BlitUtils.AddBlitPass(renderGraph, parameters, passName);
            }

            void WriteProperties(Vector2Int low, int width, int height)
            {
                RetroConsoleVolume v = volume;
                Vector3 bits = v.colorDepth.value switch
                {
                    RetroColorDepth.Bits12 => new Vector3(4, 4, 4),
                    RetroColorDepth.Bits15 => new Vector3(5, 5, 5),
                    RetroColorDepth.Bits16 => new Vector3(5, 6, 5),
                    _ => new Vector3(8, 8, 8)
                };
                float time = Time.unscaledTime;

                properties.Clear();
                properties.SetVector(LowResId, new Vector4(low.x, low.y, 1f / low.x, 1f / low.y));
                properties.SetVector(OutputId, new Vector4(width, height, 1f / width, 1f / height));
                properties.SetVector(RectId, v.GetPictureRect(width, height));
                properties.SetVector(ColorId, new Vector4(bits.x, bits.y, bits.z, v.dithering.value));
                properties.SetVector(GradeId, new Vector4(v.smoothEdges.value ? 1f : 0f, v.saturation.value, v.brightness.value, 0f));
                properties.SetVector(CrtAId, new Vector4(v.curvature.value, v.scanlines.value, v.maskStrength.value, (float)v.mask.value));
                properties.SetVector(CrtBId, new Vector4(v.colorBleed.value, v.softness.value, v.noise.value, v.vignette.value));
                properties.SetVector(CrtCId, new Vector4(v.glow.value, v.interlaceFlicker.value, v.vhsWear.value, 0f));
                // Wrapped, so the noise does not lose precision in long sessions.
                properties.SetVector(TimeId, new Vector4(Mathf.Repeat(time, 600f), Time.frameCount & 1, 0f, 0f));
            }
        }
    }
}
