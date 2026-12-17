using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Strength drill: choose a load, then time each rep while a form needle sweeps. Load relative to the
    /// estimated one-rep max sets intensity; hitting the form zone sets execution quality.
    /// </summary>
    public class LiftDrill : TrainingDrill
    {
        [SerializeField] Transform barbell;
        [SerializeField] Transform standPoint;
        [SerializeField] int targetReps = 8;
        [SerializeField] float repDuration = 1f;
        [SerializeField] float[] loadsKg = { 20f, 35f, 50f, 65f, 80f, 100f, 120f, 150f, 185f, 225f };

        float needle;
        float needleDirection = 1f;
        float repTimer;
        int reps;
        float qualitySum;
        int repCapacity;
        float load;
        float relativeLoad;
        string lastRep = "";
        bool failedRep;
        Vector3 barRest;
        Quaternion barRestRotation;
        bool barOnShoulders;
        Transform neck;

        [Tooltip("Bar position relative to the neck bone: a back squat rests the bar on the upper traps, just behind the neck.")]
        [SerializeField] float barBehindNeck = 0.08f;
        [SerializeField] float barBelowNeck = 0.02f;
        [Tooltip("Seconds after the set starts before the bar is unracked (lets the squat stance blend in first).")]
        [SerializeField] float unrackDelay = 0.2f;

        float Load => loadsKg[Mathf.Clamp(intensityLevel - 1, 0, loadsKg.Length - 1)];
        protected override string IntensityLabel => $"{Load:0} kg";
        protected override float MeterHeight => 46f;

        void Start()
        {
            if (barbell == null) return;
            barRest = barbell.localPosition;
            barRestRotation = barbell.localRotation;
            LoadBar();
        }

        public override void Adjust(int delta)
        {
            base.Adjust(delta);
            LoadBar();
        }

        // ------------------------------------------------------------------ the plates on the bar

        /// <summary>Plates per side, heaviest first: kg, diameter and thickness (scaled to the rack), colour.</summary>
        static readonly (float kg, float dia, float thick, Color color)[] PlateSet =
        {
            (25f, 0.92f, 0.060f, new Color(0.62f, 0.16f, 0.14f)),
            (20f, 0.92f, 0.050f, new Color(0.17f, 0.30f, 0.52f)),
            (15f, 0.82f, 0.045f, new Color(0.72f, 0.58f, 0.18f)),
            (10f, 0.68f, 0.040f, new Color(0.22f, 0.44f, 0.26f)),
            (5f, 0.50f, 0.032f, new Color(0.80f, 0.78f, 0.72f)),
            (2.5f, 0.40f, 0.024f, new Color(0.25f, 0.26f, 0.28f)),
            (1.25f, 0.32f, 0.020f, new Color(0.25f, 0.26f, 0.28f)),
        };
        const float BarKg = 20f, SleeveStart = 0.995f;
        Material plateMaterial;
        Transform collarL, collarR;
        readonly System.Collections.Generic.List<GameObject> plates = new System.Collections.Generic.List<GameObject>();
        float loadedKg = -1f;

        /// <summary>Puts the chosen load on the bar: real plate combinations, so a heavier choice visibly adds plates.</summary>
        void LoadBar()
        {
            if (barbell == null || Mathf.Approximately(loadedKg, Load)) return;
            loadedKg = Load;
            if (plateMaterial == null)
            {
                // The plates built into the scene are only a placeholder: take their look, then hide them.
                foreach (Transform c in barbell)
                {
                    if (c.name == "Plate")
                    {
                        var r = c.GetComponent<Renderer>();
                        if (r != null && (plateMaterial == null || r.sharedMaterial.name.Contains("Iron"))) plateMaterial = r.sharedMaterial;
                        c.gameObject.SetActive(false);
                    }
                    else if (c.name == "Collar") { if (c.localPosition.x < 0f) collarL = c; else collarR = c; }
                }
            }
            foreach (var p in plates) Destroy(p);
            plates.Clear();

            float perSide = Mathf.Max(0f, (Load - BarKg) / 2f);
            float x = SleeveStart;
            var block = new MaterialPropertyBlock();
            foreach (var (kg, dia, thick, color) in PlateSet)
            {
                while (perSide >= kg - 0.01f)
                {
                    perSide -= kg;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        plate.name = $"Plate {kg:0.##} kg";
                        Destroy(plate.GetComponent<Collider>());
                        plate.transform.SetParent(barbell, false);
                        plate.transform.localPosition = new Vector3(side * (x + thick / 2f), 0f, 0f);
                        plate.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        plate.transform.localScale = new Vector3(dia, thick / 2f, dia);
                        var r = plate.GetComponent<Renderer>();
                        if (plateMaterial != null) r.sharedMaterial = plateMaterial;
                        r.GetPropertyBlock(block);
                        block.SetColor("_BaseColor", color);
                        block.SetColor("_Color", color);
                        r.SetPropertyBlock(block);
                        plates.Add(plate);
                    }
                    x += thick + 0.004f;
                }
            }
            // The collars close the stack.
            if (collarL != null) collarL.localPosition = new Vector3(-(x + 0.02f), collarL.localPosition.y, collarL.localPosition.z);
            if (collarR != null) collarR.localPosition = new Vector3(x + 0.02f, collarR.localPosition.y, collarR.localPosition.z);
        }

        protected override void OnBegin()
        {
            player.Motor.SetLocked(true);
            player.SetPose(PlayerPose.Lift);
            if (standPoint != null) player.Motor.Teleport(standPoint.position, standPoint.eulerAngles.y);

            load = Load;
            float oneRepMax = StatEffects.OneRepMaxKg(Attr(AttributeId.Strength));
            relativeLoad = load / oneRepMax;
            // Above ~75% of 1RM the number of reps you can grind out drops quickly; fatigue lowers it further.
            float capacity = relativeLoad <= 0.75f ? targetReps + 4 : Mathf.Lerp(12f, 0f, (relativeLoad - 0.75f) / 0.5f);
            repCapacity = Mathf.FloorToInt(capacity * Mathf.Lerp(0.6f, 1f, Progression.Fatigue.Readiness));

            needle = 0f;
            needleDirection = 1f;
            reps = 0;
            qualitySum = 0f;
            repTimer = 0f;
            failedRep = false;
            lastRep = "Press [Space / LMB] when the needle is in the green zone.";
        }

        float ZoneHalfWidth
        {
            get
            {
                float mastery = Progression.GetMastery(TechniqueId.Lift);
                float masteryBonus = 1f + Mathf.Min(mastery, 100f) / 100f * 0.6f;
                float heavyPenalty = Mathf.Lerp(1.2f, 0.6f, Mathf.Clamp01(relativeLoad));
                if (mastery >= MasteryMilestones.LiftWideForm) heavyPenalty = Mathf.Lerp(heavyPenalty, 1f, 0.35f);
                float breakthrough = Progression.HasBreakthrough(Breakthroughs.PerfectForm) ? 1.2f : 1f;
                return 0.12f * masteryBonus * heavyPenalty * breakthrough * Mathf.Lerp(0.7f, 1f, Progression.Fatigue.Readiness);
            }
        }

        protected override void OnTick(float dt)
        {
            // Unrack once the squat stance has blended in, so the bar is fixed to the shoulders in the right pose.
            if (!barOnShoulders && elapsed >= unrackDelay) UnrackBar();

            float speed = 0.9f + 1.2f * Mathf.Clamp(relativeLoad, 0f, 1.5f);
            needle += needleDirection * speed * dt;
            if (needle >= 1f) { needle = 1f; needleDirection = -1f; }
            if (needle <= 0f) { needle = 0f; needleDirection = 1f; }

            if (repTimer > 0f)
            {
                repTimer -= dt;
                AnimateBar(1f - Mathf.Abs(repTimer / repDuration * 2f - 1f));
                return;
            }
            AnimateBar(0f);

            if (!player.Input.DrillPrimaryPressed) return;

            if (reps >= repCapacity)
            {
                failedRep = true;
                ImpactEffects.TrainingMiss();
                DamageNumbers.Callout(player.transform.position + Vector3.up * 2.2f, "FAILED");
                Finish(false, reps == 0
                    ? $"Failed the first rep — {load:0} kg is beyond what you can move right now. Lower the load ([)."
                    : $"Failed rep {reps + 1}: the load exceeded your remaining capacity.");
                return;
            }

            float half = ZoneHalfWidth;
            float distance = Mathf.Abs(needle - 0.5f);
            float q = distance <= half
                ? Mathf.Lerp(1f, 0.7f, distance / half)
                : Mathf.Clamp(0.35f - (distance - half), 0.05f, 0.35f);
            reps++;
            qualitySum += q;
            repTimer = repDuration;
            player.PlayRep(repDuration);
            Vector3 at = (barbell != null ? barbell.position : player.transform.position + Vector3.up * 1.5f) + Vector3.up * 0.2f;
            if (q >= 0.7f) ImpactEffects.TrainingHit(at, q);
            else ImpactEffects.TrainingPoor(at);
            DamageNumbers.Callout(player.transform.position + Vector3.up * 2.4f, q >= 0.95f ? "PERFECT" : q >= 0.7f ? "CLEAN" : "SLOPPY");
            lastRep = q >= 0.7f ? $"Rep {reps}: clean ({HudGui.Pct(q)})" : $"Rep {reps}: poor form ({HudGui.Pct(q)}) — time it in the green";
            if (reps >= targetReps) Finish(false);
        }

        /// <summary>
        /// Takes the bar off the rack onto the player's shoulders. With an animated model it then follows the neck
        /// bone down and up through the squat; the capsule fallback animates it instead.
        /// </summary>
        void UnrackBar()
        {
            if (barbell == null) return;
            neck = player.Bone(HumanBodyBones.Neck);
            if (neck == null)
            {
                unrackDelay = float.MaxValue; // capsule fallback: keep the rack-side bar animation
                return;
            }
            barOnShoulders = true;
            FollowNeck();
        }

        // After the Animator has posed the skeleton, so the bar sits on this frame's shoulders.
        void LateUpdate()
        {
            if (barOnShoulders) FollowNeck();
        }

        void FollowNeck()
        {
            // Only the neck's height and position are used: the bone tilts and twists with the clip, but a loaded bar
            // stays level and square across the shoulders. The bar mesh lies along its local X (the player's right).
            Transform body = player.transform;
            barbell.SetPositionAndRotation(neck.position - body.forward * barBehindNeck - Vector3.up * barBelowNeck, body.rotation);
        }

        void RerackBar()
        {
            if (barbell == null || !barOnShoulders) return;
            barbell.SetLocalPositionAndRotation(barRest, barRestRotation);
            barOnShoulders = false;
        }

        void AnimateBar(float t)
        {
            // On the shoulders the bar rides the squat with the body; without a model, lower it as the capsule "squats".
            if (barbell != null && !barOnShoulders) barbell.localPosition = barRest + Vector3.down * (0.45f * t);
        }

        protected override string StatusText =>
            $"Reps {reps}/{targetReps} · load {HudGui.Pct(relativeLoad)} of est. 1RM\n{lastRep}";

        protected override void DrawMeter(Rect r)
        {
            HudGui.Fill(r, HudGui.Night); HudGui.Outline(r, HudGui.Granite);
            float half = ZoneHalfWidth;
            HudGui.Fill(new Rect(r.x + r.width * (0.5f - half), r.y, r.width * half * 2f, r.height), HudGui.Pine);
            HudGui.Fill(new Rect(r.x + r.width * needle - 3f, r.y - 4f, 6f, r.height + 8f), Color.white);
        }

        protected override ExerciseOutcome BuildOutcome(bool aborted)
        {
            float oneRepMax = StatEffects.OneRepMaxKg(Attr(AttributeId.Strength));
            var o = new ExerciseOutcome
            {
                completion = (float)reps / targetReps,
                quality = reps > 0 ? qualitySum / reps : 0f,
                intensity = Mathf.Clamp(relativeLoad / 0.8f, 0f, 1.4f),
                primaryMetric = load,
                // Failing under the bar strains the upper body, more so the further past the 1RM.
                strain = failedRep ? 15f + 60f * Mathf.Clamp(relativeLoad - 1f, 0f, 0.5f) : 0f // at most 45 per failure
            };
            o.metrics.Add($"Load {load:0} kg = {HudGui.Pct(relativeLoad)} of est. 1RM ({oneRepMax:0} kg)");
            o.metrics.Add($"Reps {reps}/{targetReps}{(failedRep ? " (failed rep)" : "")}");
            o.metrics.Add($"Form quality {HudGui.Pct(o.quality)}");
            return o;
        }

        protected override void OnEnd()
        {
            RerackBar();
            AnimateBar(0f);
            if (player == null) return;
            player.Motor.SetLocked(false);
            player.SetPose(PlayerPose.None);
        }
    }
}
