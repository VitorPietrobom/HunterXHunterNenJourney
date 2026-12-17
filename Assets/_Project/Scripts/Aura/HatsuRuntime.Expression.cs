using System;
using System.Collections.Generic;
using MoonSharp.Interpreter;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The expressive half of the nen API: how a Hatsu sounds (nen.sound, nen.melody — synthesized, from presets, or
    /// the player's own audio files), how the body moves (nen.animate, nen.pose — keyframed body parts), and what the
    /// world and screen show (nen.effect, nen.title, nen.tint, nen.zoom, nen.freeze, nen.aura). None of it costs power:
    /// it's the Hatsu's look and feel, so it's free, only rate-limited against spam.
    /// </summary>
    public partial class HatsuRuntime
    {
        const int SoundsPerSecond = 16, EffectsPerSecond = 24;
        int soundBudget, effectBudget;
        float budgetSecond;

        bool Spend(ref int budget, int perSecond)
        {
            if (Time.time >= budgetSecond + 1f)
            {
                budgetSecond = Time.time;
                soundBudget = effectBudget = 0;
            }
            if (budget >= perSecond) return false;
            budget++;
            return true;
        }

        DynValue HatsuField(string key)
        {
            if (script == null) return DynValue.Nil;
            var h = script.Globals.Get("hatsu");
            return h.Type == DataType.Table ? h.Table.Get(key) : DynValue.Nil;
        }

        void AddExpressionApi(Script s, Table nen)
        {
            void Fn(string name, Func<CallbackArguments, DynValue> f) => nen[name] = DynValue.NewCallback((c, a) => f(a));

            // --- Sound
            Fn("sound", a =>
            {
                if (!Spend(ref soundBudget, SoundsPerSecond)) return DynValue.False;
                var what = Arg(a, 0);
                var opts = Arg(a, 1);
                float volume = Mathf.Clamp01(Opt(opts, "volume", 1f));
                float pitch = Mathf.Clamp(Opt(opts, "pitch", 1f), 0.25f, 3f);
                Vector3? at = SoundPosition(OptValue(opts, "at"));
                if (what.Type == DataType.Table)
                {
                    if (!TryRecipe(what, out var clip, out var error)) { Log("nen.sound: " + error); return DynValue.False; }
                    HatsuSound.Play(clip, volume, pitch, at);
                    return DynValue.True;
                }
                string name = (what.CastToString() ?? "").Trim();
                // The Hatsu's own named sounds first, then the player's files, then the presets.
                var custom = HatsuField("sounds");
                if (custom.Type == DataType.Table && custom.Table.Get(name).Type == DataType.Table)
                {
                    if (!TryRecipe(custom.Table.Get(name), out var clip, out var error)) { Log($"hatsu.sounds.{name}: {error}"); return DynValue.False; }
                    HatsuSound.Play(clip, volume, pitch, at);
                    return DynValue.True;
                }
                var file = HatsuSound.File(name);
                if (file != null)
                {
                    HatsuSound.Play(file, volume, pitch, at);
                    return DynValue.True;
                }
                string lower = name.ToLowerInvariant();
                if (HatsuSound.TryPreset(lower, out var layers))
                {
                    HatsuSound.Play(HatsuSound.Synth(layers), volume * 0.9f, pitch, at);
                    return DynValue.True;
                }
                switch (lower)
                {
                    case "whoosh": ImpactEffects.Swing(true); break;
                    case "drum": ImpactEffects.ChantBeat(1); break;
                    case "boom": ImpactEffects.RockThrow(1f); break;
                    case "crack": ImpactEffects.GuardBreak(transform.position + transform.forward + Vector3.up); break;
                    case "chime": ImpactEffects.TrainingStep(transform.position + Vector3.up * 1.5f, 4); break;
                    case "clang": ImpactEffects.Parry(transform.position + transform.forward + Vector3.up); break;
                    case "shout": ImpactEffects.PlayerEffort(); break;
                    case "surge": ImpactEffects.RenRaise(1f); break;
                    default:
                        Log($"nen.sound: no sound called \"{name}\" (a preset, a file in Hatsu/Sounds, or hatsu.sounds.{name})");
                        return DynValue.False;
                }
                return DynValue.True;
            });
            Fn("melody", a =>
            {
                if (!Spend(ref soundBudget, SoundsPerSecond)) return DynValue.False;
                var opts = Arg(a, 1);
                if (!ParseVoice(opts, out var voice, out var error)) { Log("nen.melody: " + error); return DynValue.False; }
                var clip = HatsuSound.Melody(Arg(a, 0).CastToString() ?? "", Opt(opts, "tempo", 240f), voice, out error);
                if (clip == null) { Log("nen.melody: " + error); return DynValue.False; }
                HatsuSound.Play(clip, Mathf.Clamp01(Opt(opts, "volume", 1f)), 1f, SoundPosition(OptValue(opts, "at")));
                return DynValue.NewNumber(clip.length);
            });
            Fn("sounds", a =>
            {
                var t = new Table(s);
                int i = 1;
                foreach (var f in HatsuSound.FileNames) t[i++] = f;
                foreach (var p in HatsuSound.PresetNames) t[i++] = p;
                foreach (var p in new[] { "surge", "whoosh", "drum", "boom", "crack", "chime", "clang", "shout" }) t[i++] = p;
                return DynValue.NewTable(t);
            });

            // --- The body
            Fn("animate", a =>
            {
                var motion = Motion();
                if (motion == null) return DynValue.False;
                var what = Arg(a, 0);
                if (what.IsNil() || (what.Type == DataType.String && what.String == "stop"))
                {
                    motion.Stop(0.15f);
                    return DynValue.True;
                }
                HatsuMotion.Clip clip;
                string error;
                if (what.Type == DataType.String)
                {
                    var poses = HatsuField("poses");
                    var def = poses.Type == DataType.Table ? poses.Table.Get(what.String) : DynValue.Nil;
                    if (def.Type != DataType.Table) { Log($"nen.animate: no pose called \"{what.String}\" in hatsu.poses"); return DynValue.False; }
                    clip = ParseClip(def, Arg(a, 1), out error);
                }
                else clip = ParseClip(what, Arg(a, 1), out error);
                if (clip == null) { Log("nen.animate: " + error); return DynValue.False; }
                motion.Play(clip);
                return DynValue.NewNumber(clip.Duration);
            });
            Fn("pose", a =>
            {
                string name = (Arg(a, 0).CastToString() ?? "").Trim();
                var poses = HatsuField("poses");
                var def = poses.Type == DataType.Table ? poses.Table.Get(name) : DynValue.Nil;
                if (def.Type == DataType.Table)
                {
                    var motion = Motion();
                    var clip = ParseClip(def, DynValue.Nil, out var error);
                    if (motion == null || clip == null) { if (error != null) Log($"hatsu.poses.{name}: {error}"); return DynValue.False; }
                    // An explicit time stretches (or squeezes) the whole pose to fit it.
                    if (a.Count > 1 && a[1].Type == DataType.Number) clip.speed = Mathf.Clamp(clip.Duration / Mathf.Max(0.1f, (float)a[1].Number), 0.2f, 5f);
                    motion.Play(clip);
                    return DynValue.True;
                }
                if (!Gestures.TryGetValue(name.ToLowerInvariant(), out var g) || player == null || player.Animation == null) return DynValue.False;
                player.Animation.PlayGesture(g, Num(a, 1, 0.6f));
                return DynValue.True;
            });

            // --- The world and the screen
            Fn("effect", a =>
            {
                if (!Spend(ref effectBudget, EffectsPerSecond)) return DynValue.False;
                var first = Arg(a, 0);
                var opts = first.Type == DataType.Table ? first : Arg(a, 1);
                string kindName = (first.Type == DataType.String ? first.String : OptValue(opts, "kind").CastToString() ?? "burst").Trim().ToLowerInvariant();
                if (!HatsuFx.Kinds.TryGetValue(kindName, out var kind))
                {
                    Log($"nen.effect: no effect called \"{kindName}\" (try {string.Join(", ", HatsuFx.Kinds.Keys)})");
                    return DynValue.False;
                }
                var spec = new HatsuFx.Spec
                {
                    kind = kind,
                    color = ParseColor(OptValue(opts, "color")),
                    color2 = OptValue(opts, "color2").IsNil() ? default : ParseColor(OptValue(opts, "color2")),
                    size = Opt(opts, "size", -1f),
                    seconds = Opt(opts, "seconds", -1f),
                    speed = Opt(opts, "speed", -1f),
                    gravity = Opt(opts, "gravity", 0f),
                    spread = Opt(opts, "spread", -1f),
                    glow = Opt(opts, "glow", -1f),
                    count = (int)Opt(opts, "count", -1f),
                    particle = OptValue(opts, "particle").CastToString(),
                    follow = ResolveAnchor(OptValue(opts, "follow")),
                };
                bool raised = kind == HatsuFx.Kind.Burst || kind == HatsuFx.Kind.Sparkle || kind == HatsuFx.Kind.Light;
                spec.at = Point(opts, 0f);
                // A body part ('right_hand') is already at the right height: no lift unless asked.
                var anchorAt = ResolveAnchor(OptValue(opts, "at"));
                bool onBone = IsBone(anchorAt) || (anchorAt == null && IsBone(spec.follow));
                float defaultLift = raised && !onBone ? 1f : 0f;
                // Ground effects (rings, pillars, rain, vortices, waves, fountains) stand on the ground even when aimed at
                // something floating; the rest start where their anchor is.
                bool grounded = kind == HatsuFx.Kind.Ring || kind == HatsuFx.Kind.Pillar || kind == HatsuFx.Kind.Rain
                                || kind == HatsuFx.Kind.Vortex || kind == HatsuFx.Kind.Wave || kind == HatsuFx.Kind.Fountain;
                float baseY = !grounded && anchorAt != null && anchorAt.GetComponent<HatsuConstruct>() != null ? anchorAt.position.y - (raised ? 1f : 0f)
                    : anchorAt != null && !grounded ? anchorAt.position.y : transform.position.y;
                spec.at.y = baseY + Opt(opts, "lift", defaultLift);
                if (spec.follow != null && OptValue(opts, "at").IsNil()) spec.at = spec.follow.position + Vector3.up * Opt(opts, "lift", defaultLift);
                if (kind == HatsuFx.Kind.Trail && spec.follow == null) spec.follow = ResolveAnchor(OptValue(opts, "at")) ?? transform;
                var to = PointOf(OptValue(opts, "to"));
                if (to.HasValue)
                {
                    spec.to = to.Value + Vector3.up * (kind == HatsuFx.Kind.Lightning ? 1f : 0f);
                    spec.hasTo = true;
                }
                else if (kind == HatsuFx.Kind.Wave)
                {
                    spec.to = spec.at + transform.forward;
                    spec.hasTo = true;
                }
                return HatsuFx.Play(spec) ? DynValue.True : DynValue.False;
            });
            Fn("title", a =>
            {
                var opts = Arg(a, 1);
                HatsuFx.Title(Arg(a, 0).CastToString() ?? "", OptValue(opts, "sub").CastToString(), ParseColor(OptValue(opts, "color")),
                    Opt(opts, "seconds", 2f));
                return DynValue.Nil;
            });
            Fn("tint", a =>
            {
                HatsuFx.Tint(ParseColor(Arg(a, 0)), Num(a, 1, 0.8f), Num(a, 2, 0.3f));
                return DynValue.Nil;
            });
            Fn("zoom", a =>
            {
                ThirdPersonCamera.Zoom(Num(a, 0, 0.3f), Num(a, 1, 0.8f));
                return DynValue.Nil;
            });
            Fn("freeze", a =>
            {
                HitFeedback.Hitstop(Mathf.Clamp(Num(a, 0, 0.08f), 0f, 0.3f));
                return DynValue.Nil;
            });
            Fn("aura", a =>
            {
                var opts = Arg(a, 0);
                if (player == null || player.Aura == null) return DynValue.False;
                var colorValue = OptValue(opts, "color");
                player.Aura.OverrideLook(colorValue.IsNil() ? (Color?)null : ParseColor(colorValue), Opt(opts, "size", 1f),
                    Opt(opts, "seconds", 3f), OptValue(opts, "flare").CastToBool());
                return DynValue.True;
            });
        }

        /// <summary>
        /// Makes the body of a conjured thing: a built-in shape, or the script's own — profile (a lathe), outline (an
        /// extruded flat shape) and/or parts (pieces assembled in its frame).
        /// </summary>
        /// <summary>The shield looks nen.shield's third argument can pick (look = ...).</summary>
        public static readonly string[] ShieldLooks = { "bubble", "aura", "dome", "wall", "buckler" };

        /// <summary>
        /// What a shield looks like: { look = 'bubble' | 'aura' | 'dome' | 'wall' | 'buckler', size = 1, color, glow,
        /// opacity, pulse, spin } — or its own shape (profile / outline / parts, as in nen.conjure) placed the look's way.
        /// It sits on the body: a bubble round it, an aura hugging it, a dome over you on the ground, a wall in front that
        /// turns with you, a buckler on the left forearm.
        /// </summary>
        HatsuConstruct ShieldVisual(DynValue opts, float seconds)
        {
            string look = (OptValue(opts, "look").CastToString() ?? "").Trim().ToLowerInvariant();
            bool own = !OptValue(opts, "profile").IsNil() || !OptValue(opts, "outline").IsNil() || !OptValue(opts, "parts").IsNil();
            if (System.Array.IndexOf(ShieldLooks, look) < 0) look = own ? "wall" : "bubble";
            float size = Mathf.Clamp(Opt(opts, "size", 1f), 0.3f, 3f);
            var color = ParseColor(OptValue(opts, "color"));

            // The body it covers: its middle and height (the Hunter's origin isn't at the feet).
            Vector3 middle = transform.position;
            float tall = 1.8f;
            var skins = GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length > 0)
            {
                var b = skins[0].bounds;
                foreach (var r in skins) b.Encapsulate(r.bounds);
                if (b.size.y > 0.8f && b.size.y < 4f) { middle = b.center; tall = b.size.y; }
            }
            middle.x = transform.position.x;
            middle.z = transform.position.z;
            float feet = middle.y - tall * 0.5f;

            HatsuConstruct c;
            string error = null;
            Vector3 Shaped(Vector3 dims) => dims * size;
            HatsuConstruct Make(HatsuConstruct.Shape shape, Vector3 at, Vector3 dims)
            {
                if (!own) return HatsuConstruct.Create(shape, at, dims, color, seconds);
                var built = BuildConstruct(opts, shape, at, dims, seconds, out error);
                return built;
            }
            switch (look)
            {
                case "aura": // hugging the body, a hardened skin of aura
                    c = Make(HatsuConstruct.Shape.Sphere, middle, Shaped(new Vector3(tall * 0.42f, tall * 1.04f, tall * 0.34f)));
                    if (c == null) break;
                    c.FollowFacing(transform, Vector3.zero);
                    c.SetOpacity(Opt(opts, "opacity", 0.3f));
                    c.Pulse(Opt(opts, "pulse", 0.04f), 2.5f);
                    break;
                case "dome": // over you, standing on the ground
                    c = Make(HatsuConstruct.Shape.Dome, new Vector3(middle.x, feet, middle.z), Shaped(new Vector3(tall * 1.2f, tall * 2.3f, tall * 1.2f)) /* a dome is half as tall as its height: 1.15 x the body */);
                    if (c == null) break;
                    c.Follow(transform, Vector3.zero);
                    c.SetOpacity(Opt(opts, "opacity", 0.4f));
                    break;
                case "wall": // a panel in front that turns with you
                {
                    float ahead = 0.75f * Mathf.Max(1f, size);
                    var at = middle + transform.forward * ahead;
                    c = Make(HatsuConstruct.Shape.Cube, at, Shaped(new Vector3(tall * 0.75f, tall * 1.05f, 0.06f)));
                    if (c == null) break;
                    c.Face(transform.forward);
                    c.FollowFacing(transform, new Vector3(0f, 0f, ahead));
                    c.SetOpacity(Opt(opts, "opacity", 0.55f));
                    break;
                }
                case "buckler": // a round shield on the left forearm
                {
                    var hand = Bone("left_hand");
                    c = Make(HatsuConstruct.Shape.Disc, hand != null ? hand.position : middle, Shaped(new Vector3(0.55f, 0.55f, 0.55f)));
                    if (c == null) break;
                    if (hand != null) c.Attach(hand, AimFrom("left_hand"), transform, -0.12f, new Vector3(0f, 0f, 90f));
                    else c.FollowFacing(transform, new Vector3(-0.35f, 0f, 0.2f));
                    c.SetOpacity(Opt(opts, "opacity", 0.8f));
                    break;
                }
                default: // a bubble round you, centred on the body
                    c = Make(HatsuConstruct.Shape.Sphere, middle, Shaped(new Vector3(tall * 0.72f, tall * 1.12f, tall * 0.72f)));
                    if (c == null) break;
                    c.Follow(transform, Vector3.zero);
                    c.SetOpacity(Opt(opts, "opacity", 0.35f));
                    break;
            }
            if (c == null)
            {
                Log("nen.shield: " + (error ?? "couldn't build that look"));
                return null;
            }
            c.SetGlow(Opt(opts, "glow", 0.6f));
            if (OptValue(opts, "spin").Type == DataType.Number) c.Spin(Opt(opts, "spin", 0f));
            if (look != "aura" && OptValue(opts, "pulse").Type == DataType.Number) c.Pulse(Opt(opts, "pulse", 0.05f), Opt(opts, "pulse_rate", 1.5f));
            return c;
        }

        HatsuConstruct BuildConstruct(DynValue opts, HatsuConstruct.Shape shape, Vector3 at, Vector3 dims, float seconds, out string error)
        {
            error = null;
            var color = ParseColor(OptValue(opts, "color"));
            var profile = OptValue(opts, "profile");
            var outline = OptValue(opts, "outline");
            var parts = OptValue(opts, "parts");
            string weaponKind = WeaponKind(opts);
            if (weaponKind != null) return BuildWeapon(opts, weaponKind, at, color, seconds, out error);
            if (profile.IsNil() && outline.IsNil() && parts.IsNil()) return HatsuConstruct.Create(shape, at, dims, color, seconds);

            UnityEngine.Mesh mesh = null;
            Vector3 scale = Vector3.one * Mathf.Clamp(Opt(opts, "size", 1f), 0.1f, 12f);
            if (!profile.IsNil())
            {
                var points = Points(profile, 48, out error);
                if (points == null) return null;
                for (int i = 0; i < points.Count; i++) points[i] = new Vector2(Mathf.Max(0f, points[i].x), points[i].y);
                mesh = HatsuConstruct.Lathe(points);
                if (mesh == null) { error = "a profile needs at least 2 points { radius, height }"; return null; }
            }
            else if (!outline.IsNil())
            {
                var points = Points(outline, 64, out error);
                if (points == null) return null;
                mesh = HatsuConstruct.Extrude(points, Mathf.Clamp(Opt(opts, "depth", 0.1f), 0.01f, 2f));
                if (mesh == null) { error = "the outline needs at least 3 points and mustn't cross itself"; return null; }
            }
            var c = HatsuConstruct.CreateCustom(mesh, at, scale, color, seconds);
            if (mesh != null && OptValue(opts, "flat").CastToBool()) c.transform.GetChild(0).localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (parts.Type == DataType.Table)
            {
                int n = parts.Table.Length;
                if (n > 24) { Destroy(c.gameObject); error = "a construct can have at most 24 parts"; return null; }
                for (int i = 1; i <= n; i++)
                {
                    var part = parts.Table.Get(i);
                    if (part.Type != DataType.Table) continue;
                    float size = Mathf.Clamp(Opt(part, "size", 0.3f), 0.02f, 8f);
                    var partSize = new Vector3(Mathf.Clamp(Opt(part, "width", size), 0.02f, 8f), Mathf.Clamp(Opt(part, "height", size), 0.02f, 8f),
                        Mathf.Clamp(Opt(part, "length", size), 0.02f, 8f));
                    var pos = new Vector3(Mathf.Clamp(Opt(part, "x", 0f), -8f, 8f), Mathf.Clamp(Opt(part, "y", 0f), -8f, 8f), Mathf.Clamp(Opt(part, "z", 0f), -8f, 8f));
                    var rot = OptValue(part, "turn");
                    var euler = new Vector3(Opt(rot, "x", Opt(part, "pitch", 0f)), Opt(rot, "y", Opt(part, "yaw", 0f)), Opt(rot, "z", Opt(part, "roll", 0f)));
                    UnityEngine.Mesh partMesh = null;
                    if (!OptValue(part, "profile").IsNil())
                    {
                        var pts = Points(OptValue(part, "profile"), 48, out error);
                        if (pts != null) partMesh = HatsuConstruct.Lathe(pts);
                    }
                    else if (!OptValue(part, "outline").IsNil())
                    {
                        var pts = Points(OptValue(part, "outline"), 64, out error);
                        if (pts != null) partMesh = HatsuConstruct.Extrude(pts, Mathf.Clamp(Opt(part, "depth", 0.05f), 0.01f, 2f));
                    }
                    if (partMesh != null) partSize = Vector3.one * size;
                    var partColor = OptValue(part, "color").IsNil() ? color : ParseColor(OptValue(part, "color"));
                    c.AddPart(OptValue(part, "shape").CastToString(), partMesh, pos * scale.x, partSize * scale.x, euler, partColor);
                }
            }
            return c;
        }

        /// <summary>The weapon a conjure asks for (weapon = 'sword' | { kind = 'sword', ... }, or shape = 'sword'), or null.</summary>
        static string WeaponKind(DynValue opts)
        {
            var w = OptValue(opts, "weapon");
            string kind = w.Type == DataType.String ? w.String : w.Type == DataType.Table ? OptValue(w, "kind").CastToString() : null;
            if (kind == null && w.Type == DataType.Table)
            {
                // Mix and match: { blade = 'katana', handle = 'spear' } puts one weapon's head on another's hilt.
                string head = (OptValue(w, "blade").CastToString() ?? OptValue(w, "head").CastToString())?.Trim().ToLowerInvariant();
                string hilt = OptValue(w, "handle").CastToString()?.Trim().ToLowerInvariant();
                if (head != null || hilt != null) return head == null ? hilt : hilt == null || hilt == head ? head : head + "+" + hilt;
                // A design of its own with nothing named: it goes on a sword's hilt.
                if (!OptValue(w, "outline").IsNil() || OptValue(w, "blade").Type == DataType.Table || !OptValue(w, "parts").IsNil()) return "sword";
            }
            if (kind == null)
            {
                string shape = (OptValue(opts, "shape").CastToString() ?? "").Trim().ToLowerInvariant();
                // shape = 'sword' works too, but the older shapes keep their meaning (shape = 'spear' is still the thrown lance).
                return HatsuWeapons.Kinds.ContainsKey(shape) && !Shapes.ContainsKey(shape) ? shape : null;
            }
            return kind.Trim().ToLowerInvariant();
        }

        HatsuConstruct BuildWeapon(DynValue opts, string kind, Vector3 at, Color color, float seconds, out string error)
        {
            error = null;
            if (!HatsuWeapons.IsKind(kind))
            {
                string shown = kind.Replace("+", "' on a '");
                string kinds = string.Join(", ", HatsuWeapons.Kinds.Keys);
                error = kind.Contains("+") && kind.Contains("claws")
                    ? "claws only come whole: weapon = 'claws'"
                    : $"no weapon called '{shown}' (try {kinds})";
                return null;
            }
            var w = OptValue(opts, "weapon");
            var tuning = new HatsuWeapons.Tuning
            {
                length = Mathf.Clamp(Opt(w, "length", 1f), 0.4f, 2.5f),
                width = Mathf.Clamp(Opt(w, "width", 1f), 0.4f, 3f),
                curve = Mathf.Clamp(Opt(w, "curve", 0f), -0.3f, 0.3f),
            };
            Color Pick(string key, Color fallback) => OptValue(opts, key).IsNil() ? fallback : ParseColor(OptValue(opts, key));
            var handle = Pick("handle_color", Color.Lerp(color, Color.black, 0.55f));
            var guard = Pick("guard_color", Color.Lerp(color, Color.white, 0.45f));
            var blade = Pick("blade_color", color);
            float scale = Mathf.Clamp(Opt(opts, "size", 1f), 0.2f, 6f);
            // finish / edge / edge_color may sit on the options or inside weapon = { ... }.
            DynValue Either(string key) => !OptValue(w, key).IsNil() ? OptValue(w, key) : OptValue(opts, key);
            var look = new HatsuWeapons.Look();
            var finish = Either("finish");
            if (!finish.IsNil())
            {
                string name = finish.Type == DataType.String ? finish.String.Trim().ToLowerInvariant() : "";
                if (!HatsuWeapons.Finishes.TryGetValue(name, out look.finish))
                {
                    error = $"no finish called \"{finish.ToPrintString()}\" (try aura, steel, crystal, dark)";
                    return null;
                }
            }
            var edge = Either("edge");
            if (edge.Type == DataType.Boolean) look.noEdge = !edge.Boolean;
            if (!Either("edge_color").IsNil()) look.edgeColor = ParseColor(Either("edge_color"));
            var design = WeaponDesign(w, out error);
            if (error != null) return null;
            if (design?.outline != null && HatsuWeapons.Split(kind, out _, out string ownHilt)) kind = ownHilt; // its blade is its own
            var c = HatsuConstruct.CreateCustom(null, at, Vector3.one, color, seconds);
            float reach = HatsuWeapons.Build(c, kind, scale, tuning, blade, handle, guard, look, design);
            if (!OptValue(opts, "instant").CastToBool()) c.Assemble(0.32f); // forges itself from the grip out, and shatters at the end
            c.Reach = Mathf.Max(0.3f, reach * scale * 0.8f);
            c.WeaponKind = kind;
            c.WeaponScale = scale;
            c.WeaponReach = reach;
            return c;
        }

        /// <summary>
        /// A weapon's own design: outline = { {along, across}, ... } (or blade = that list) draws its blade, and
        /// parts = { ... } adds pieces along it. Null when it has neither.
        /// </summary>
        HatsuWeapons.Design WeaponDesign(DynValue w, out string error)
        {
            error = null;
            if (w.Type != DataType.Table) return null;
            var outline = OptValue(w, "outline");
            if (outline.IsNil() && OptValue(w, "blade").Type == DataType.Table) outline = OptValue(w, "blade");
            var parts = OptValue(w, "parts");
            if (outline.IsNil() && parts.IsNil()) return null;
            var design = new HatsuWeapons.Design { thickness = Mathf.Clamp(Opt(w, "thickness", 0.02f), 0.005f, 0.2f) };
            if (!outline.IsNil())
            {
                design.outline = Points(outline, 64, out error);
                if (design.outline == null) { error = "weapon outline: " + error; return null; }
                if (design.outline.Count < 3) { error = "a weapon's outline needs at least 3 points { along, across }"; return null; }
                for (int i = 0; i < design.outline.Count; i++)
                    design.outline[i] = new Vector2(Mathf.Clamp(design.outline[i].x, -0.5f, 3f), Mathf.Clamp(design.outline[i].y, -1f, 1f));
                if (WeaponSketch.CrossesItself(design.outline) || HatsuConstruct.Extrude(design.outline, 0.02f) == null)
                {
                    error = "the weapon's outline mustn't cross itself (go round the shape once, in order)";
                    return null;
                }
            }
            if (parts.Type == DataType.Table)
            {
                int n = parts.Table.Length;
                if (n > 24) { error = "a weapon can have at most 24 parts"; return null; }
                for (int i = 1; i <= n; i++)
                {
                    var part = parts.Table.Get(i);
                    if (part.Type != DataType.Table) continue;
                    var piece = new HatsuWeapons.Piece();
                    string shape = OptValue(part, "shape").CastToString()?.Trim().ToLowerInvariant();
                    if (!OptValue(part, "outline").IsNil())
                    {
                        piece.outline = Points(OptValue(part, "outline"), 32, out error);
                        if (piece.outline == null) { error = $"weapon part {i}: {error}"; return null; }
                        if (HatsuConstruct.Extrude(piece.outline, 0.02f) == null)
                        {
                            error = $"weapon part {i}: its outline needs 3+ points and mustn't cross itself";
                            return null;
                        }
                    }
                    else if (shape == null || System.Array.IndexOf(HatsuWeapons.PieceShapes, shape) < 0)
                    {
                        error = $"weapon part {i}: shape is 'cone', 'cylinder', 'sphere' or 'cube' (or give it an outline)";
                        return null;
                    }
                    else piece.shape = shape;
                    var atList = OptValue(part, "at");
                    float F(string key, int index, float fallback)
                    {
                        if (atList.Type == DataType.Table)
                        {
                            var v = atList.Table.Get(index);
                            if (v.Type == DataType.Number) return (float)v.Number;
                            return Opt(atList, key, fallback);
                        }
                        return Opt(part, key, fallback);
                    }
                    piece.at = new Vector3(Mathf.Clamp(F("side", 3, 0f), -1f, 1f), Mathf.Clamp(F("across", 2, 0f), -1f, 1f),
                        Mathf.Clamp(F("along", 1, 0f), -0.6f, 3f));
                    float size = Mathf.Clamp(Opt(part, "size", 0.05f), 0.005f, 1f);
                    piece.length = Mathf.Clamp(Opt(part, "length", size), 0.005f, 2f);
                    piece.width = Mathf.Clamp(Opt(part, "width", piece.shape == "cone" ? size * 0.5f : size), 0.005f, 1f);
                    piece.depth = Mathf.Clamp(Opt(part, "depth", piece.outline != null ? 0.012f : piece.width), 0.005f, 1f);
                    piece.dir = Direction(OptValue(part, "point"), piece.shape == "cylinder" ? Vector3.forward : Vector3.up);
                    piece.mirror = OptValue(part, "mirror").CastToBool();
                    piece.paint = OptValue(part, "paint").CastToString()?.Trim().ToLowerInvariant();
                    if (OptValue(part, "glow").CastToBool()) piece.paint = "edge";
                    if (!OptValue(part, "color").IsNil()) piece.color = ParseColor(OptValue(part, "color"));
                    design.pieces.Add(piece);
                }
            }
            return design;
        }

        /// <summary>Which way a weapon part points: 'edge', 'spine', 'tip', 'back', 'side', or { along, across, side }.</summary>
        static Vector3 Direction(DynValue v, Vector3 fallback)
        {
            if (v.Type == DataType.String)
                switch (v.String.Trim().ToLowerInvariant())
                {
                    case "edge": return Vector3.up;
                    case "spine": return Vector3.down;
                    case "tip": case "forward": return Vector3.forward;
                    case "back": case "grip": return Vector3.back;
                    case "side": return Vector3.right;
                }
            if (v.Type == DataType.Table)
            {
                var d = new Vector3(Opt(v, "side", NumAt(v, 3)), Opt(v, "across", NumAt(v, 2)), Opt(v, "along", NumAt(v, 1)));
                if (d.sqrMagnitude > 1e-6f) return d.normalized;
            }
            return fallback;
        }

        static float NumAt(DynValue list, int index)
        {
            var v = list.Table.Get(index);
            return v.Type == DataType.Number ? (float)v.Number : 0f;
        }

        /// <summary>A list of 2D points: { {x, y}, {x, y}, ... } or { {x = .., y = ..}, ... }.</summary>
        static List<Vector2> Points(DynValue list, int max, out string error)
        {
            error = null;
            if (list.Type != DataType.Table) { error = "points must be a list like { {0.2, 0}, {0.4, 0.5}, {0, 1} }"; return null; }
            int n = list.Table.Length;
            if (n > max) { error = $"at most {max} points"; return null; }
            var points = new List<Vector2>(n);
            for (int i = 1; i <= n; i++)
            {
                var p = list.Table.Get(i);
                if (p.Type != DataType.Table) { error = $"point {i} isn't {{x, y}}"; return null; }
                var x = p.Table.Get(1);
                var y = p.Table.Get(2);
                if (x.Type != DataType.Number) x = p.Table.Get("x");
                if (y.Type != DataType.Number) y = p.Table.Get("y");
                if (x.Type != DataType.Number || y.Type != DataType.Number) { error = $"point {i} isn't {{x, y}}"; return null; }
                points.Add(new Vector2(Mathf.Clamp((float)x.Number, -8f, 8f), Mathf.Clamp((float)y.Number, -8f, 8f)));
            }
            return points;
        }

        HatsuMotion Motion() => player != null && player.Animation != null ? HatsuMotion.For(player.Animation.Animator) : null;

        /// <summary>Where a sound plays from: a foe, an object or a point in 3D; "me" or nothing plays it flat.</summary>
        Vector3? SoundPosition(DynValue v)
        {
            if (v.IsNil() || (v.Type == DataType.String && v.String == "me")) return null;
            var p = PointOf(v);
            return p.HasValue ? p.Value + Vector3.up : (Vector3?)null;
        }

        /// <summary>A foe, an object, "me", or { x, z } as a point; null for anything else.</summary>
        Vector3? PointOf(DynValue v)
        {
            var anchor = ResolveAnchor(v);
            if (anchor != null) return anchor.position;
            if (v.Type == DataType.Table && v.Table.Get("x").Type == DataType.Number && v.Table.Get("z").Type == DataType.Number)
                return new Vector3((float)v.Table.Get("x").Number, transform.position.y, (float)v.Table.Get("z").Number);
            return null;
        }

        // ------------------------------------------------------------------ Parsing sound recipes and animations

        static readonly Dictionary<string, HatsuSound.Wave> Waves = new Dictionary<string, HatsuSound.Wave>
        {
            ["sine"] = HatsuSound.Wave.Sine, ["square"] = HatsuSound.Wave.Square, ["saw"] = HatsuSound.Wave.Saw,
            ["triangle"] = HatsuSound.Wave.Triangle, ["noise"] = HatsuSound.Wave.Noise, ["pulse"] = HatsuSound.Wave.Pulse,
        };

        static bool TryRecipe(DynValue t, out AudioClip clip, out string error)
        {
            clip = null;
            if (OptValue(t, "melody").Type == DataType.String)
            {
                if (!ParseVoice(t, out var voice, out error)) return false;
                clip = HatsuSound.Melody(t.Table.Get("melody").String, Opt(t, "tempo", 240f), voice, out error);
                return clip != null;
            }
            if (!ParseLayers(t, out var layers, out error)) return false;
            clip = HatsuSound.Synth(layers);
            return clip != null;
        }

        /// <summary>A sound recipe: one voice, or { layers = { voice, voice, ... } } mixed together.</summary>
        static bool ParseLayers(DynValue t, out List<HatsuSound.Voice> layers, out string error)
        {
            layers = new List<HatsuSound.Voice>();
            error = null;
            var list = OptValue(t, "layers");
            if (list.Type == DataType.Table)
            {
                int n = list.Table.Length;
                if (n == 0 || n > 8) { error = "layers needs 1 to 8 voices"; return false; }
                for (int i = 1; i <= n; i++)
                {
                    if (!ParseVoice(list.Table.Get(i), out var v, out error)) { error = $"layer {i}: {error}"; return false; }
                    layers.Add(v);
                }
                return true;
            }
            if (!ParseVoice(t, out var one, out error)) return false;
            layers.Add(one);
            return true;
        }

        static bool ParseVoice(DynValue t, out HatsuSound.Voice v, out string error)
        {
            v = HatsuSound.Voice.Default;
            error = null;
            if (t.IsNil()) return true;
            if (t.Type != DataType.Table) { error = "a sound recipe is a table, like { wave = 'saw', pitch = 'C4', length = 0.5 }"; return false; }
            var waveName = OptValue(t, "wave").CastToString();
            if (waveName != null && !Waves.TryGetValue(waveName.Trim().ToLowerInvariant(), out v.wave))
            {
                error = $"wave \"{waveName}\" isn't one of sine, square, saw, triangle, noise, pulse";
                return false;
            }
            if (!PitchOf(OptValue(t, "pitch"), 440f, out v.pitch, out error)) return false;
            if (!PitchOf(OptValue(t, "to"), -1f, out v.to, out error)) return false;
            v.pitch = Mathf.Clamp(v.pitch, 20f, 12000f);
            if (v.to > 0f) v.to = Mathf.Clamp(v.to, 20f, 12000f);
            v.length = Mathf.Clamp(Opt(t, "length", 0.4f), 0.02f, 4f);
            v.attack = Mathf.Clamp(Opt(t, "attack", 0.01f), 0.001f, 4f);
            v.release = Mathf.Clamp(Opt(t, "release", Opt(t, "decay", Mathf.Min(0.25f, v.length * 0.6f))), 0.005f, 4f);
            v.volume = Mathf.Clamp01(Opt(t, "volume", 0.8f));
            v.vibrato = Mathf.Clamp(Opt(t, "vibrato", 0f), 0f, 12f);
            v.vibratoRate = Mathf.Clamp(Opt(t, "vibrato_rate", 6f), 0.1f, 40f);
            v.tremolo = Mathf.Clamp01(Opt(t, "tremolo", 0f));
            v.noise = Mathf.Clamp01(Opt(t, "noise", 0f));
            v.echo = Mathf.Clamp(Opt(t, "echo", 0f), 0f, 0.85f);
            v.echoTime = Mathf.Clamp(Opt(t, "echo_time", 0.18f), 0.03f, 1f);
            v.crush = Mathf.Clamp01(Opt(t, "crush", 0f));
            v.harmonics = Mathf.Clamp(Opt(t, "harmonics", 0f), 0f, 2f);
            v.delay = Mathf.Clamp(Opt(t, "delay", 0f), 0f, 4f);
            var chord = OptValue(t, "chord");
            if (chord.Type == DataType.Table)
            {
                var list = new List<float>();
                for (int i = 1; i <= chord.Table.Length && i <= 6; i++)
                    if (chord.Table.Get(i).Type == DataType.Number) list.Add(Mathf.Clamp((float)chord.Table.Get(i).Number, -36f, 36f));
                if (list.Count > 0) v.chord = list.ToArray();
            }
            return true;
        }

        static bool PitchOf(DynValue value, float fallback, out float hz, out string error)
        {
            error = null;
            hz = fallback;
            if (value.IsNil()) return true;
            if (value.Type == DataType.Number) { hz = (float)value.Number; return true; }
            if (HatsuSound.TryPitch(value.CastToString(), out hz)) return true;
            error = $"pitch \"{value.CastToString()}\" isn't a note (C4, F#5, Bb3) or a number in Hz";
            return false;
        }

        static readonly HashSet<string> KeyFields = new HashSet<string> { "t", "at", "time", "ease", "lift", "spin", "lean", "muscles" };

        /// <summary>
        /// An animation: a list of keys { t = seconds, ease = ..., part = value | { axis = value }, lift, spin, lean },
        /// with options (speed, hold, blend, loops, mirror) on the same table or in <paramref name="opts"/>.
        /// </summary>
        static HatsuMotion.Clip ParseClip(DynValue keys, DynValue opts, out string error)
        {
            error = null;
            if (keys.Type != DataType.Table) { error = "an animation is a list of keys: { { t = 0, right_arm = { raise = 1 } }, ... }"; return null; }
            int n = keys.Table.Length;
            if (n == 0) { error = "the animation has no keys"; return null; }
            if (n > 32) { error = "an animation can have at most 32 keys"; return null; }
            var clip = new HatsuMotion.Clip();
            float lastTime = 0f;
            for (int i = 1; i <= n; i++)
            {
                var key = keys.Table.Get(i);
                if (key.Type != DataType.Table) { error = $"key {i} isn't a table"; return null; }
                float time = Opt(key, "t", Opt(key, "time", Opt(key, "at", i == 1 ? 0f : lastTime + 0.25f)));
                time = Mathf.Clamp(time, 0f, 10f);
                lastTime = time;
                var ease = HatsuMotion.ParseEase(OptValue(key, "ease").CastToString());
                foreach (var pair in key.Table.Pairs)
                {
                    if (pair.Key.Type != DataType.String) continue;
                    string part = pair.Key.String;
                    if (KeyFields.Contains(part)) continue;
                    if (pair.Value.Type == DataType.Number)
                    {
                        if (!HatsuMotion.AddKey(clip, part, "", (float)pair.Value.Number, time, ease)) { error = UnknownPart(part, ""); return null; }
                    }
                    else if (pair.Value.Type == DataType.Table)
                    {
                        foreach (var axis in pair.Value.Table.Pairs)
                        {
                            if (axis.Key.Type != DataType.String || axis.Value.Type != DataType.Number) continue;
                            if (!HatsuMotion.AddKey(clip, part, axis.Key.String, (float)axis.Value.Number, time, ease)) { error = UnknownPart(part, axis.Key.String); return null; }
                        }
                    }
                }
                var muscles = OptValue(key, "muscles");
                if (muscles.Type == DataType.Table)
                    foreach (var m in muscles.Table.Pairs)
                        if (m.Key.Type == DataType.String && m.Value.Type == DataType.Number
                            && !HatsuMotion.AddKey(clip, m.Key.String, "", (float)m.Value.Number, time, ease)) { error = $"\"{m.Key.String}\" isn't a Unity muscle name"; return null; }
                if (OptValue(key, "lift").Type == DataType.Number) clip.lift.Add(new HatsuMotion.Key { time = time, value = Mathf.Clamp(Opt(key, "lift", 0f), -0.8f, 3f), ease = ease });
                if (OptValue(key, "spin").Type == DataType.Number) clip.spin.Add(new HatsuMotion.Key { time = time, value = Mathf.Clamp(Opt(key, "spin", 0f), -1440f, 1440f), ease = ease });
                if (OptValue(key, "lean").Type == DataType.Number) clip.lean.Add(new HatsuMotion.Key { time = time, value = Mathf.Clamp(Opt(key, "lean", 0f), -80f, 80f), ease = ease });
            }
            HatsuMotion.Finish(clip);
            float Option(string name, float fallback) => Opt(opts, name, Opt(keys, name, fallback));
            clip.speed = Mathf.Clamp(Option("speed", 1f), 0.2f, 5f);
            clip.hold = Mathf.Clamp(Option("hold", 0.3f), 0f, 5f);
            clip.blend = Mathf.Clamp(Option("blend", 0.12f), 0.02f, 1f);
            clip.loops = Mathf.Clamp((int)Option("loops", 1f), 1, 20);
            var mirror = OptValue(opts, "mirror").IsNil() ? OptValue(keys, "mirror") : OptValue(opts, "mirror");
            clip.mirror = mirror.CastToBool();
            if (clip.Duration > 12f) { error = "an animation can last 12 seconds at most"; return null; }
            return clip;
        }

        static string UnknownPart(string part, string axis)
        {
            if (string.IsNullOrEmpty(axis))
                return $"\"{part}\" isn't a body part (use {string.Join(", ", HatsuMotion.PartNames)}, or muscles = {{ ['Left Arm Down-Up'] = 0.5 }})";
            return $"\"{part}.{axis}\": that part has no such axis (see the reference: arm raise/forward/twist, elbow bend/twist, leg forward/out/twist, hand bend/side/fist/spread, ...)";
        }

        /// <summary>Checks a Hatsu's named sounds and poses when it's loaded, so a typo shows up at once.</summary>
        static string ValidateExpression(Table hatsu)
        {
            var sounds = hatsu.Get("sounds");
            if (!sounds.IsNil())
            {
                if (sounds.Type != DataType.Table) return "hatsu.sounds must be a table of named sound recipes.";
                foreach (var pair in sounds.Table.Pairs)
                {
                    if (pair.Value.Type != DataType.Table) return $"hatsu.sounds.{pair.Key.CastToString()} must be a recipe table.";
                    string error;
                    if (OptValue(pair.Value, "melody").Type == DataType.String) { if (!ParseVoice(pair.Value, out _, out error)) return $"hatsu.sounds.{pair.Key.CastToString()}: {error}"; }
                    else if (!ParseLayers(pair.Value, out _, out error)) return $"hatsu.sounds.{pair.Key.CastToString()}: {error}";
                }
            }
            var poses = hatsu.Get("poses");
            if (!poses.IsNil())
            {
                if (poses.Type != DataType.Table) return "hatsu.poses must be a table of named animations.";
                foreach (var pair in poses.Table.Pairs)
                    if (ParseClip(pair.Value, DynValue.Nil, out var error) == null) return $"hatsu.poses.{pair.Key.CastToString()}: {error}";
            }
            return null;
        }
    }
}
