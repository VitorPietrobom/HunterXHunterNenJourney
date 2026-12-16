using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Melee weapons a Hatsu can conjure (nen.conjure { weapon = 'sword' }), built from basic shapes with a little
    /// detail: a sword is a cylinder grip, a pommel, a crossguard bar and a diamond-section blade that tapers to a point.
    ///
    /// Every weapon is laid out the same way, so it can be held, thrown or orbited: the grip is at the origin, the
    /// business end points along +Z, the blade's edges run along ±Y (its flat faces look along ±X).
    /// </summary>
    public static class HatsuWeapons
    {
        /// <summary>What the script can ask for, and how each looks.</summary>
        public static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        {
            ["sword"] = "a cross-hilted longsword", ["greatsword"] = "a two-handed blade", ["dagger"] = "a short knife",
            ["katana"] = "a curved single blade with a round guard", ["spear"] = "a long shaft and a leaf head",
            ["axe"] = "a bearded axe head on a haft", ["hammer"] = "a heavy block head", ["scythe"] = "a long curved blade on a pole",
            ["staff"] = "a pole capped at both ends", ["rapier"] = "a thin straight blade with a ring guard",
        };

        /// <summary>Shapes the script may tune: multipliers on the blade (or head) length and width, and a bend.</summary>
        public struct Tuning
        {
            public float length, width, curve;
            public static Tuning Default => new Tuning { length = 1f, width = 1f, curve = 0f };
        }

        /// <summary>
        /// Builds <paramref name="kind"/> onto a construct (made with no body of its own) at <paramref name="scale"/>.
        /// Returns how far it reaches from the grip, in metres, or a negative number for an unknown kind.
        /// </summary>
        public static float Build(HatsuConstruct c, string kind, float scale, Tuning t, Color blade, Color handle, Color guard)
        {
            var b = new Builder(c, scale, blade, handle, guard);
            float L = t.length, W = t.width;
            switch (kind)
            {
                case "sword":
                    b.Cylinder(-0.1f, 0.1f, 0.034f, b.handle);
                    b.Ring(-0.045f, 0.04f);
                    b.Ring(0.045f, 0.04f);
                    b.Ball(-0.125f, 0.062f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.115f), new Vector3(0.04f, 0.27f, 0.035f), b.guard);
                    b.Ball(new Vector3(0f, 0.135f, 0.115f), 0.045f, b.guard); // the guard's finials
                    b.Ball(new Vector3(0f, -0.135f, 0.115f), 0.045f, b.guard);
                    b.Fuller(0.13f, 0.8f * L * 0.7f, 0.018f, t.curve);
                    return b.Blade(0.13f, 0.8f * L, 0.075f * W, 0.018f, 0.15f, 0.8f, t.curve);
                case "greatsword":
                    b.Cylinder(-0.18f, 0.18f, 0.042f, b.handle);
                    b.Ring(-0.06f, 0.05f);
                    b.Ring(0.06f, 0.05f);
                    b.Ball(-0.21f, 0.08f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.055f, 0.42f, 0.05f), b.guard);
                    b.Box(new Vector3(0f, 0f, 0.27f), new Vector3(0.035f, 0.15f, 0.09f), b.guard); // the ricasso collar
                    b.Fuller(0.3f, 1.25f * L * 0.65f, 0.026f, t.curve);
                    return b.Blade(0.22f, 1.25f * L, 0.12f * W, 0.026f, 0.22f, 0.85f, t.curve);
                case "dagger":
                    b.Cylinder(-0.06f, 0.06f, 0.03f, b.handle);
                    b.Ball(-0.075f, 0.045f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.07f), new Vector3(0.03f, 0.13f, 0.03f), b.guard);
                    return b.Blade(0.085f, 0.3f * L, 0.05f * W, 0.014f, 0.1f, 0.75f, t.curve);
                case "katana":
                    b.Cylinder(-0.15f, 0.15f, 0.034f, b.handle);
                    for (int i = 0; i < 5; i++) b.Ring(-0.12f + i * 0.06f, 0.038f); // the wrapped grip
                    b.Cylinder(-0.165f, -0.15f, 0.04f, b.guard);
                    b.Disc(0.16f, 0.1f, b.guard);
                    b.Cylinder(0.165f, 0.2f, 0.03f, b.guard); // the collar
                    return b.Blade(0.2f, 0.95f * L, 0.036f * W, 0.012f, 0.09f, 0.9f, t.curve != 0f ? t.curve : -0.07f);
                case "rapier":
                    b.Cylinder(-0.09f, 0.09f, 0.028f, b.handle);
                    b.Ball(-0.11f, 0.05f, b.guard);
                    b.Box(new Vector3(0f, 0f, 0.1f), new Vector3(0.025f, 0.22f, 0.025f), b.guard);
                    b.Torus(0.035f, 0.13f, b.guard); // the knuckle loop round the hand
                    return b.Blade(0.11f, 0.95f * L, 0.022f * W, 0.012f, 0.12f, 0.6f, t.curve);
                case "spear":
                    b.Cylinder(-0.55f, 1.05f * L, 0.034f, b.handle);
                    b.Ball(-0.56f, 0.05f, b.guard);
                    b.Cylinder(1.02f * L, 1.09f * L, 0.05f, b.guard);
                    return b.Blade(1.08f * L, 0.32f, 0.09f * W, 0.024f, 0.17f, 0.9f, t.curve);
                case "axe":
                {
                    b.Cylinder(-0.14f, 0.62f * L, 0.04f, b.handle);
                    b.Ball(-0.15f, 0.05f, b.guard);
                    float z = 0.5f * L;
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.06f, 0.08f, 0.14f), b.guard); // the eye round the haft
                    b.Outline(new[]
                    {
                        new Vector2(z - 0.06f, 0.03f), new Vector2(z + 0.06f, 0.03f), new Vector2(z + 0.18f, 0.2f * W),
                        new Vector2(z + 0.1f, 0.27f * W), new Vector2(z, 0.29f * W), new Vector2(z - 0.12f, 0.26f * W),
                        new Vector2(z - 0.17f, 0.19f * W),
                    }, 0.025f, b.blade);
                    b.Box(new Vector3(0f, -0.07f, z), new Vector3(0.04f, 0.07f, 0.07f), b.guard); // the back spike
                    return z + 0.2f;
                }
                case "hammer":
                {
                    b.Cylinder(-0.15f, 0.55f * L, 0.04f, b.handle);
                    b.Ball(-0.16f, 0.05f, b.guard);
                    float z = 0.58f * L;
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.13f, 0.3f * W, 0.13f), b.blade);
                    b.DiscAcross(new Vector3(0f, 0.155f * W, z), 0.16f, b.guard);
                    b.DiscAcross(new Vector3(0f, -0.155f * W, z), 0.16f, b.guard);
                    b.Box(new Vector3(0f, 0f, z), new Vector3(0.14f, 0.06f, 0.14f), b.guard); // the band
                    return z + 0.1f;
                }
                case "scythe":
                {
                    float top = 1f * L;
                    b.Cylinder(-0.4f, top, 0.034f, b.handle);
                    b.Cylinder(top - 0.06f, top + 0.02f, 0.05f, b.guard);
                    b.Outline(new[]
                    {
                        new Vector2(top + 0.02f, 0.02f), new Vector2(top, -0.2f * W), new Vector2(top - 0.07f, -0.42f * W),
                        new Vector2(top - 0.2f, -0.62f * W), new Vector2(top - 0.38f, -0.78f * W),
                        new Vector2(top - 0.28f, -0.6f * W), new Vector2(top - 0.16f, -0.42f * W),
                        new Vector2(top - 0.1f, -0.22f * W), new Vector2(top - 0.08f, -0.02f),
                    }, 0.02f, b.blade);
                    return top + 0.1f;
                }
                case "staff":
                    b.Cylinder(-0.75f * L, 0.75f * L, 0.04f, b.handle);
                    b.Ball(-0.78f * L, 0.08f * W, b.blade);
                    b.Ball(0.78f * L, 0.08f * W, b.blade);
                    b.Cylinder(-0.72f * L, -0.66f * L, 0.056f, b.guard);
                    b.Cylinder(0.66f * L, 0.72f * L, 0.056f, b.guard);
                    return 0.85f * L;
                default:
                    return -1f;
            }
        }

        /// <summary>Places the parts at one scale and keeps the three colours to hand.</summary>
        class Builder
        {
            readonly HatsuConstruct c;
            readonly float s;
            public readonly Color blade, handle, guard;

            public Builder(HatsuConstruct c, float scale, Color blade, Color handle, Color guard)
            {
                this.c = c;
                s = scale;
                this.blade = blade;
                this.handle = handle;
                this.guard = guard;
            }

            /// <summary>A rod along Z from <paramref name="z0"/> to <paramref name="z1"/>.</summary>
            public void Cylinder(float z0, float z1, float diameter, Color color) =>
                c.AddPart("cylinder", null, new Vector3(0f, 0f, (z0 + z1) * 0.5f) * s, new Vector3(diameter, z1 - z0, diameter) * s,
                    new Vector3(90f, 0f, 0f), color);

            /// <summary>A thin band round the grip (the wrapping).</summary>
            public void Ring(float z, float diameter) => Cylinder(z - 0.006f, z + 0.006f, diameter, guard);

            public void Ball(float z, float diameter, Color color) => Ball(new Vector3(0f, 0f, z), diameter, color);

            public void Ball(Vector3 at, float diameter, Color color) =>
                c.AddPart("sphere", null, at * s, Vector3.one * diameter * s, Vector3.zero, color);

            public void Box(Vector3 at, Vector3 size, Color color) => c.AddPart("cube", null, at * s, size * s, Vector3.zero, color);

            /// <summary>A round guard facing along the blade (a tsuba).</summary>
            public void Disc(float z, float diameter, Color color) =>
                c.AddPart("disc", null, new Vector3(0f, 0f, z) * s, new Vector3(diameter, 1f, diameter) * s, new Vector3(90f, 0f, 0f), color);

            /// <summary>A round face looking along ±Y (a hammer's striking face).</summary>
            public void DiscAcross(Vector3 at, float diameter, Color color) =>
                c.AddPart("disc", null, at * s, new Vector3(diameter, 1f, diameter) * s, Vector3.zero, color);

            /// <summary>A loop in the plane of the edges, round the hand (a rapier's knuckle guard).</summary>
            public void Torus(float z, float diameter, Color color) =>
                c.AddPart("ring", null, new Vector3(0f, 0f, z) * s, new Vector3(diameter * 0.5f, 1f, diameter * 0.5f) * s,
                    new Vector3(0f, 0f, 90f), color);

            /// <summary>A flat shape drawn with x along the weapon (Z) and y across it (Y), thickened along X.</summary>
            public void Outline(Vector2[] points, float depth, Color color)
            {
                var mesh = HatsuConstruct.Extrude(points, depth);
                if (mesh != null) c.AddPart(null, mesh, Vector3.zero, Vector3.one * s, new Vector3(0f, -90f, 0f), color);
            }

            /// <summary>The groove down the middle of a straight blade, so its ridge reads from any side.</summary>
            public void Fuller(float z, float length, float thickness, float curve)
            {
                if (Mathf.Abs(curve) > 0.001f) return; // a bent blade would leave a straight groove behind
                Box(new Vector3(0f, 0f, z + length * 0.5f), new Vector3(thickness * 1.1f, 0.01f, length), guard);
            }

            /// <summary>A blade from <paramref name="z"/>: returns where its point ends.</summary>
            public float Blade(float z, float length, float width, float thickness, float tip, float taper, float curve)
            {
                var mesh = BladeMesh(length, width, thickness, Mathf.Min(tip, length * 0.5f), taper, curve);
                c.AddPart(null, mesh, new Vector3(0f, 0f, z) * s, Vector3.one * s, Vector3.zero, blade);
                return z + length;
            }
        }

        static readonly Dictionary<string, Mesh> bladeCache = new Dictionary<string, Mesh>();

        /// <summary>
        /// A blade along +Z from z = 0: a diamond cross-section (edges at ±Y, the spine ridge at ±X) that narrows by
        /// <paramref name="taper"/> toward the tip, then closes to a point over <paramref name="tip"/>. A curve bends it
        /// toward +Y (negative toward -Y), more and more along its length. Flat-shaded, so every facet catches light.
        /// </summary>
        public static Mesh BladeMesh(float length, float width, float thickness, float tip, float taper, float curve)
        {
            string key = $"{length:0.###}|{width:0.###}|{thickness:0.###}|{tip:0.###}|{taper:0.##}|{curve:0.###}";
            if (bladeCache.TryGetValue(key, out var cached) && cached != null) return cached;

            int segments = Mathf.Abs(curve) > 0.001f ? 8 : 2;
            float body = length - tip;
            Vector3 Bend(float z) => new Vector3(0f, curve * length * (z / length) * (z / length), z);

            // Cross-section rings along the body: right ridge, top edge, left ridge, bottom edge.
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= segments; i++)
            {
                float z = body * i / segments;
                float w = Mathf.Lerp(1f, taper, (float)i / segments) * width * 0.5f;
                float t = Mathf.Lerp(1f, 0.8f, (float)i / segments) * thickness * 0.5f;
                Vector3 c = Bend(z);
                rings.Add(new[] { c + new Vector3(t, 0f, 0f), c + new Vector3(0f, w, 0f), c + new Vector3(-t, 0f, 0f), c + new Vector3(0f, -w, 0f) });
            }
            Vector3 point = Bend(length);

            var verts = new List<Vector3>();
            var tris = new List<int>();
            // Both windings, like the extruded outlines: it reads right from every side whatever the shader culls.
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                verts.Add(a);
                verts.Add(c);
                verts.Add(b);
                for (int i = 0; i < 6; i++) tris.Add(n + i);
            }
            for (int i = 0; i < segments; i++)
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) % 4;
                    Vector3 a = rings[i][k], b = rings[i][k2], c = rings[i + 1][k2], d = rings[i + 1][k];
                    Tri(a, c, b);
                    Tri(a, d, c);
                }
            var last = rings[segments];
            for (int k = 0; k < 4; k++) Tri(last[k], point, last[(k + 1) % 4]);
            var first = rings[0];
            Tri(first[0], first[1], first[2]);
            Tri(first[0], first[2], first[3]);

            var mesh = new Mesh { name = "Hatsu blade" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            bladeCache[key] = mesh;
            return mesh;
        }
    }
}
