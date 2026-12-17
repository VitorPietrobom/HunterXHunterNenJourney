using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Lifecycle shared by every exercise: start → tick → score → submit to the ProgressionService.
    /// Drills never change attributes themselves; they only build a validated <see cref="ExerciseOutcome"/>.
    /// </summary>
    public abstract class TrainingDrill : Interactable
    {
        [SerializeField] protected ExerciseDefinition definition;
        [SerializeField] protected int intensityLevel = 2;
        [SerializeField] protected float maxSessionSeconds = 120f;

        float readinessSum;
        int readinessSamples;

        protected PlayerContext player;
        protected bool running;
        protected float elapsed;

        public override bool IsBusy => running;
        /// <summary>How many drill sessions are running right now (the aura drills hold Ten on purpose).</summary>
        public static int RunningCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRunningCount() => RunningCount = 0;
        public ExerciseDefinition Definition => definition;
        protected int MaxLevel => definition != null ? definition.maxIntensityLevel : 5;
        protected float AverageReadiness => readinessSamples > 0 ? readinessSum / readinessSamples : Progression.Fatigue.Readiness;
        protected double Attr(AttributeId id) => Progression.GetAttribute(id);

        protected abstract string IntensityLabel { get; }
        protected abstract void OnBegin();
        protected abstract void OnTick(float dt);
        protected abstract ExerciseOutcome BuildOutcome(bool aborted);
        protected abstract string StatusText { get; }
        protected virtual void OnEnd() { }
        protected virtual void DrawMeter(Rect r) { }
        protected virtual float MeterHeight => 0f;

        public override string GetPrompt()
        {
            if (running) return "[E] End session early";
            if (definition != null && definition.requiresAura && !Progression.IsAuraAwakened)
                return $"{displayName} — requires aura awakening (Meditation Stone)";
            return $"[E] Start {displayName} · {IntensityLabel}   [ / ] change intensity\n<size=11>{Description()}</size>";
        }

        /// <summary>One line for the prompt: what the drill is and what it trains.</summary>
        string Description()
        {
            if (definition == null) return "";
            var trains = new System.Text.StringBuilder();
            foreach (var t in definition.targets)
            {
                if (trains.Length > 0) trains.Append(", ");
                trains.Append(AttributeInfo.Label(t.attribute));
            }
            return $"{definition.description} Trains {trains}.";
        }

        public override void Adjust(int delta)
        {
            int next = Mathf.Clamp(intensityLevel + delta, 1, MaxLevel);
            if (next == intensityLevel) return;
            intensityLevel = next;
            Session.PushNotice($"{displayName} intensity: {IntensityLabel}", 2f);
        }

        public override void Interact(PlayerContext ctx)
        {
            if (running)
            {
                Finish(true);
                return;
            }
            if (definition == null)
            {
                Debug.LogError($"{name}: no ExerciseDefinition assigned.", this);
                return;
            }
            if (definition.requiresAura && !Progression.IsAuraAwakened)
            {
                Session.PushNotice("You cannot sense your aura yet. Awaken it at the Meditation Stone.");
                return;
            }
            var area = definition.stressedArea;
            if (area != BodyArea.None && Progression.GetStrain(area) >= ProgressionService.StrainBlockThreshold)
            {
                Session.PushNotice($"Your {ProgressionService.AreaName(area)} is strained ({Progression.GetStrain(area):0}). Rest at the bench before training it again.", 3f);
                return;
            }
            if (!CanStart(ctx, out string reason))
            {
                Session.PushNotice(reason);
                return;
            }
            player = ctx;
            running = true;
            RunningCount++;
            elapsed = 0f;
            if (definition.category == ExerciseCategory.Physical) player.Aura.SuppressRen = true;
            readinessSum = 0f;
            readinessSamples = 0;
            OnBegin();
        }

        protected virtual bool CanStart(PlayerContext ctx, out string reason)
        {
            reason = null;
            return true;
        }

        protected virtual void Update()
        {
            if (!running) return;
            float dt = Time.deltaTime;
            elapsed += dt;
            readinessSum += Progression.Fatigue.Readiness;
            readinessSamples++;
            OnTick(dt);
            if (running && elapsed > maxSessionSeconds) Finish(true, "Session timed out.");
        }

        protected void Finish(bool aborted, string reason = null)
        {
            if (!running) return;
            running = false;
            RunningCount = Mathf.Max(0, RunningCount - 1);
            var outcome = BuildOutcome(aborted);
            outcome.readiness = AverageReadiness;
            if (reason != null) outcome.endReason = reason;
            else if (aborted && outcome.endReason == null) outcome.endReason = "Session ended early.";
            OnEnd();
            player.Aura.SuppressRen = false;
            Vector3 head = player.transform.position + Vector3.up * 2.2f;
            if (!aborted && outcome.completion >= 0.99f)
            {
                ImpactEffects.TrainingComplete(player.transform.position + Vector3.up * 1.2f, outcome.quality);
                DamageNumbers.Callout(head, outcome.quality >= 0.85f ? "EXCELLENT SESSION" : outcome.quality >= 0.6f ? "SESSION COMPLETE" : "DONE — WORK ON FORM");
            }
            else if (!aborted) ImpactEffects.TrainingMiss();
            Progression.ApplyExercise(definition, outcome);
            player = null;
        }

        protected override void OnDisable()
        {
            if (running)
            {
                running = false;
                RunningCount = Mathf.Max(0, RunningCount - 1);
                OnEnd();
                if (player != null) player.Aura.SuppressRen = false;
            }
            base.OnDisable();
        }

        void OnGUI()
        {
            if (!running || Session == null || Session.InputBlocked) return;
            var meter = HudGui.DrillPanel($"{displayName} — {IntensityLabel}", StatusText + "\n<size=11>[E] end early</size>", MeterHeight);
            if (MeterHeight > 0f) DrawMeter(meter);
            DrawWorldGuides();
        }

        /// <summary>On-screen guides in the world (a marker over the next target), drawn after the drill panel.</summary>
        protected virtual void DrawWorldGuides() { }

        /// <summary>A bobbing marker over a world point, with its distance; nothing when it is behind the camera.</summary>
        protected static void DrawMarker(Vector3 world, string label, Color color)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 s = cam.WorldToScreenPoint(world + Vector3.up * (0.15f * Mathf.Sin(Time.unscaledTime * 5f)));
            if (s.z <= 0f) return;
            var r = new Rect(s.x - 60f, Screen.height - s.y - 30f, 120f, 40f);
            var old = GUI.color;
            GUI.color = color;
            HudGui.ShadowLabel(new Rect(r.x, r.y, r.width, 26f), "<size=22><b>▼</b></size>", HudGui.Center);
            GUI.color = old;
            HudGui.ShadowLabel(new Rect(r.x, r.y - 18f, r.width, 20f), $"<size=12><b>{label}</b></size>", HudGui.Center);
        }

        /// <summary>Makes a renderer glow (or stop glowing) through its instanced material.</summary>
        protected static void Glow(Renderer r, Color color, float strength)
        {
            if (r == null) return;
            var mat = r.material;
            if (strength > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * strength);
            }
            else mat.SetColor("_EmissionColor", Color.black);
        }
    }
}
