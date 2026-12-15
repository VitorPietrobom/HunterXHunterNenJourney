using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HunterAwakening
{
    /// <summary>Someone whose aura is drawn around their silhouette (see <see cref="AuraSilhouette"/>).</summary>
    public interface IAuraSilhouetteSource
    {
        /// <summary>The body's renderers: their union is the silhouette.</summary>
        IReadOnlyList<Renderer> SilhouetteRenderers { get; }
        /// <summary>The mask material for this source (AuraMask; its _Color is set each frame).</summary>
        Material SilhouetteMaterial { get; }
        Color SilhouetteColor { get; }
        /// <summary>0..1: how strongly the aura shows now (0 hides it).</summary>
        float SilhouetteStrength { get; }
        /// <summary>How far (metres) the aura stands off the body.</summary>
        float SilhouetteReach { get; }
        Vector3 SilhouetteCenter { get; }
    }

    /// <summary>
    /// Draws the aura the way the anime does: one soft shape standing off the hunter's silhouette, never over the body.
    /// The body is drawn flat into a mask, blurred outward (more upward than down, so the aura rises), and composited
    /// around the outline with a slowly wavering edge — one continuous shape whatever the model's meshes are. A URP
    /// render-graph pass enqueued on every game camera while any source is showing.
    /// </summary>
    public static class AuraSilhouette
    {
        static readonly List<IAuraSilhouetteSource> sources = new List<IAuraSilhouetteSource>();
        static AuraSilhouettePass pass;

        public static void Register(IAuraSilhouetteSource source)
        {
            if (!sources.Contains(source)) sources.Add(source);
            Hook();
        }

        public static void Unregister(IAuraSilhouetteSource source) => sources.Remove(source);

        static bool hooked;
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game) return;
            bool any = false;
            foreach (var s in sources)
                if (s != null && s.SilhouetteStrength > 0.01f) { any = true; break; }
            if (!any) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            pass ??= AuraSilhouettePass.Create();
            if (pass == null) return;
            pass.Prepare(camera, sources);
            data.scriptableRenderer.EnqueuePass(pass);
        }

        class AuraSilhouettePass : ScriptableRenderPass
        {
            Material composite;
            readonly List<(Renderer renderer, Material material, int submesh)> draws = new List<(Renderer, Material, int)>();
            Vector2 radiusUV;

            public static AuraSilhouettePass Create()
            {
                var shader = Resources.Load<Shader>("Shaders/AuraSilhouette");
                if (shader == null) return null;
                return new AuraSilhouettePass
                {
                    composite = CoreUtils.CreateEngineMaterial(shader),
                    renderPassEvent = RenderPassEvent.AfterRenderingTransparents,
                    requiresIntermediateTexture = true,
                };
            }

            /// <summary>Gathers this frame's bodies and works out how far the aura reaches on screen.</summary>
            public void Prepare(Camera camera, List<IAuraSilhouetteSource> list)
            {
                draws.Clear();
                float radiusPx = 0f;
                float pixelsHigh = camera.pixelHeight;
                float tanHalf = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                foreach (var s in list)
                {
                    if (s == null || s.SilhouetteStrength <= 0.01f || s.SilhouetteMaterial == null) continue;
                    float distance = Vector3.Dot(s.SilhouetteCenter - camera.transform.position, camera.transform.forward);
                    if (distance < 0.3f) continue;
                    float pixelsPerMetre = pixelsHigh / (2f * distance * tanHalf);
                    // The blur's reach: the visible band comes out at roughly half of it.
                    radiusPx = Mathf.Max(radiusPx, s.SilhouetteReach * 2.2f * pixelsPerMetre);
                    float a = Mathf.Clamp01(s.SilhouetteStrength);
                    Color c = s.SilhouetteColor;
                    s.SilhouetteMaterial.SetColor("_Color", new Color(c.r * a, c.g * a, c.b * a, a));
                    foreach (var r in s.SilhouetteRenderers)
                    {
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                        int count = r is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.subMeshCount
                                  : r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : 1;
                        for (int i = 0; i < count; i++) draws.Add((r, s.SilhouetteMaterial, i));
                    }
                }
                radiusPx = Mathf.Min(radiusPx, pixelsHigh * 0.3f);
                radiusUV = new Vector2(radiusPx / Mathf.Max(1f, camera.pixelWidth), radiusPx / Mathf.Max(1f, pixelsHigh));
            }

            class MaskData { public List<(Renderer renderer, Material material, int submesh)> draws; }
            class BlitData { public TextureHandle source, mask; public Material material; public int pass; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                if (draws.Count == 0 || composite == null) return;
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (resources.isActiveTargetBackBuffer) return;

                var desc = cameraData.cameraTargetDescriptor;
                desc.depthStencilFormat = GraphicsFormat.None;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                desc.graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm;
                TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "_AuraMask", true, FilterMode.Bilinear);
                var half = desc;
                half.width = Mathf.Max(1, desc.width / 2);
                half.height = Mathf.Max(1, desc.height / 2);
                TextureHandle blurX = UniversalRenderer.CreateRenderGraphTexture(graph, half, "_AuraBlurX", false, FilterMode.Bilinear);
                TextureHandle blurY = UniversalRenderer.CreateRenderGraphTexture(graph, half, "_AuraBlurY", false, FilterMode.Bilinear);

                composite.SetVector("_AuraRadius", radiusUV);
                composite.SetFloat("_AuraTime", Time.time);
                composite.SetFloat("_AuraOpacity", 0.85f);

                using (var builder = graph.AddRasterRenderPass<MaskData>("Aura silhouette mask", out var data))
                {
                    data.draws = draws;
                    builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((MaskData d, RasterGraphContext ctx) =>
                    {
                        foreach (var (renderer, material, submesh) in d.draws)
                            if (renderer != null) ctx.cmd.DrawRenderer(renderer, material, submesh, 0);
                    });
                }
                Blit(graph, "Aura blur across", mask, mask, blurX, 0);
                Blit(graph, "Aura blur up", blurX, mask, blurY, 1);
                Blit(graph, "Aura composite", blurY, mask, resources.activeColorTexture, 2);
            }

            void Blit(RenderGraph graph, string name, TextureHandle source, TextureHandle mask, TextureHandle target, int shaderPass)
            {
                using var builder = graph.AddRasterRenderPass<BlitData>(name, out var data);
                data.source = source;
                data.mask = mask;
                data.material = composite;
                data.pass = shaderPass;
                builder.UseTexture(source);
                if (shaderPass == 2) builder.UseTexture(mask);
                builder.SetRenderAttachment(target, 0, AccessFlags.Write);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((BlitData d, RasterGraphContext ctx) =>
                {
                    if (d.pass == 2) d.material.SetTexture("_AuraMask", d.mask);
                    Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, d.pass);
                });
            }
        }
    }
}
