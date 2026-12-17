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
        /// <summary>1 or more: how much taller than its reach the aura towers above the head and shoulders.</summary>
        float SilhouetteRise { get; }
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
            /// <summary>
            /// One aura on screen: its body's draws and how far its glow reaches. Each is masked, blurred and composited
            /// on its own, so one fighter's aura size never leaks into another's (a single shared blur used the largest).
            /// </summary>
            class Group
            {
                public readonly List<(Renderer renderer, Material material, int submesh)> draws = new List<(Renderer, Material, int)>();
                public Vector2 radiusUV;
                public float radiusPx, rise;
            }

            /// <summary>More auras than this on screen share the last group's pass (at the largest of their reaches).</summary>
            const int MaxGroups = 6;

            Shader shader;
            readonly List<Material> composites = new List<Material>();
            readonly List<Group> groups = new List<Group>();
            int used;

            public static AuraSilhouettePass Create()
            {
                var shader = Resources.Load<Shader>("Shaders/AuraSilhouette");
                if (shader == null) return null;
                return new AuraSilhouettePass
                {
                    shader = shader,
                    renderPassEvent = RenderPassEvent.AfterRenderingTransparents,
                    requiresIntermediateTexture = true,
                };
            }

            Material Composite(int index)
            {
                while (composites.Count <= index) composites.Add(CoreUtils.CreateEngineMaterial(shader));
                return composites[index];
            }

            /// <summary>Gathers this frame's bodies and works out how far each aura reaches on screen.</summary>
            public void Prepare(Camera camera, List<IAuraSilhouetteSource> list)
            {
                used = 0;
                float pixelsHigh = camera.pixelHeight;
                float tanHalf = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                foreach (var s in list)
                {
                    if (s == null || s.SilhouetteStrength <= 0.01f || s.SilhouetteMaterial == null) continue;
                    float distance = Vector3.Dot(s.SilhouetteCenter - camera.transform.position, camera.transform.forward);
                    if (distance < 0.3f) continue;
                    float pixelsPerMetre = pixelsHigh / (2f * distance * tanHalf);
                    Group g;
                    if (used < MaxGroups)
                    {
                        if (groups.Count <= used) groups.Add(new Group());
                        g = groups[used++];
                        g.draws.Clear();
                        g.radiusPx = 0f;
                        g.rise = 1f;
                    }
                    else g = groups[used - 1];
                    // How far the body is grown: the visible band ends a little inside it (the edge sits where the
                    // falloff crosses the threshold).
                    g.radiusPx = Mathf.Max(g.radiusPx, s.SilhouetteReach * 1.25f * pixelsPerMetre);
                    g.rise = Mathf.Max(g.rise, s.SilhouetteRise);
                    float a = Mathf.Clamp01(s.SilhouetteStrength);
                    Color c = s.SilhouetteColor;
                    s.SilhouetteMaterial.SetColor("_Color", new Color(c.r * a, c.g * a, c.b * a, a));
                    foreach (var r in s.SilhouetteRenderers)
                    {
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                        int count = r is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.subMeshCount
                                  : r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : 1;
                        for (int i = 0; i < count; i++) g.draws.Add((r, s.SilhouetteMaterial, i));
                    }
                }
                for (int i = 0; i < used; i++)
                {
                    // Up to half the screen: a huge aura close to the camera should fill the frame, not stop at a fixed band.
                    float px = Mathf.Min(groups[i].radiusPx, pixelsHigh * 0.5f);
                    groups[i].radiusUV = new Vector2(px / Mathf.Max(1f, camera.pixelWidth), px / Mathf.Max(1f, pixelsHigh));
                }
            }

            class MaskData { public List<(Renderer renderer, Material material, int submesh)> draws; }
            class BlitData { public TextureHandle source, mask; public Material material; public int pass; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                if (used == 0 || shader == null) return;
                var resources = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (resources.isActiveTargetBackBuffer) return;

                var desc = cameraData.cameraTargetDescriptor;
                desc.depthStencilFormat = GraphicsFormat.None;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                desc.graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm;
                var half = desc;
                half.width = Mathf.Max(1, desc.width / 2);
                half.height = Mathf.Max(1, desc.height / 2);

                for (int gi = 0; gi < used; gi++)
                {
                    var group = groups[gi];
                    if (group.draws.Count == 0) continue;
                    var composite = Composite(gi);
                    composite.SetVector("_AuraRadius", group.radiusUV);
                    composite.SetFloat("_AuraRise", group.rise);
                    composite.SetFloat("_AuraTime", Time.time);
                    composite.SetFloat("_AuraOpacity", 0.85f);

                    TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "_AuraMask", true, FilterMode.Bilinear);
                    TextureHandle blurX = UniversalRenderer.CreateRenderGraphTexture(graph, half, "_AuraBlurX", false, FilterMode.Bilinear);
                    TextureHandle blurY = UniversalRenderer.CreateRenderGraphTexture(graph, half, "_AuraBlurY", false, FilterMode.Bilinear);

                    using (var builder = graph.AddRasterRenderPass<MaskData>("Aura silhouette mask", out var data))
                    {
                        data.draws = group.draws;
                        builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                        builder.AllowPassCulling(false);
                        builder.SetRenderFunc((MaskData d, RasterGraphContext ctx) =>
                        {
                            foreach (var (renderer, material, submesh) in d.draws)
                                if (renderer != null) ctx.cmd.DrawRenderer(renderer, material, submesh, 0);
                        });
                    }
                    Blit(graph, "Aura blur across", mask, mask, blurX, 0, composite);
                    Blit(graph, "Aura blur up", blurX, mask, blurY, 1, composite);
                    Blit(graph, "Aura composite", blurY, mask, resources.activeColorTexture, 2, composite);
                }
            }

            void Blit(RenderGraph graph, string name, TextureHandle source, TextureHandle mask, TextureHandle target, int shaderPass, Material composite)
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
