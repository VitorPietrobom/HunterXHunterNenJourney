using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A short rest: fast immediate-fatigue recovery, slow accumulated-fatigue recovery, and a partial top-up of health
    /// and aura (up to <see cref="HealthCap"/> and <see cref="AuraCap"/>; aura has no passive regeneration). A full
    /// recovery takes a night's sleep in a <see cref="Bed"/>. Only active time counts.
    /// </summary>
    public class RestBench : Interactable
    {
        [SerializeField] Transform seatPoint;
        [SerializeField] float healPerSecond = 15f;
        /// <summary>How far a bench rest brings health and aura back (fractions of the maximum).</summary>
        public const float HealthCap = 0.6f, AuraCap = 0.4f;

        PlayerContext player;
        bool resting;
        float restTime;
        /// <summary>Immediate fatigue when the rest began (a tired rest seen through trains Recovery Rate).</summary>
        float startFatigue;
        bool restCounted;

        public override bool IsBusy => resting;

        public override string GetPrompt() => resting ? "[E] Stand up"
            : Progression.IsAuraAwakened ? "[E] Rest a while (some aura and health back; recovers fatigue and stamina)" : "[E] Rest a while (some health back; recovers fatigue and stamina)";

        public override void Interact(PlayerContext ctx)
        {
            if (resting) Stop();
            else Begin(ctx);
        }

        void Begin(PlayerContext ctx)
        {
            player = ctx;
            resting = true;
            restTime = 0f;
            startFatigue = Progression.Fatigue.Immediate;
            restCounted = false;
            Session.IsResting = true;
            player.Motor.SetLocked(true);
            player.SetPose(PlayerPose.Rest);
            if (seatPoint != null) player.Motor.Teleport(seatPoint.position, seatPoint.eulerAngles.y);
        }

        void Stop()
        {
            if (!resting) return;
            resting = false;
            if (Session != null) Session.IsResting = false; // may already be gone when the scene unloads
            if (player != null)
            {
                player.Motor.SetLocked(false);
                player.SetPose(PlayerPose.None);
            }
            player = null;
        }

        void Update()
        {
            if (!resting) return;
            restTime += Time.deltaTime;
            float healthRoom = player.Health.Max * HealthCap - player.Health.Current;
            if (healthRoom > 0f) player.Health.Heal(Mathf.Min(healthRoom, healPerSecond * Time.deltaTime));
            player.Vitals.RestoreFull();
            if (Progression.IsAuraAwakened)
            {
                var aura = player.Aura;
                float rate = aura.Capacity / StatEffects.RestRefillSeconds(Progression.GetAttribute(AttributeId.RecoveryRate));
                float cap = aura.Capacity * AuraCap;
                if (aura.Current < cap)
                {
                    Progression.SetAuraCurrent(Mathf.Min(cap, aura.Current + rate * Time.deltaTime), aura.Capacity);
                    if (aura.Current >= cap) Session.PushNotice("That's all a bench can give. Sleep in a bed to restore your aura fully.", 3.5f);
                }
            }
            if (!restCounted && Progression.Fatigue.Immediate <= RecoveryTraining.RestDoneFatigue)
            {
                restCounted = true;
                if (RecoveryTraining.CompleteRest(Progression, startFatigue, restTime))
                    Session.PushNotice("A deliberate rest after hard work — your body learns to recover (Recovery Rate).", 4f);
            }
            if (player.Input.Move.sqrMagnitude > 0.25f) Stop();
        }

        protected override void OnDisable()
        {
            Stop();
            base.OnDisable();
        }

        void OnGUI()
        {
            if (!resting || Session.InputBlocked) return;
            var f = Progression.Fatigue;
            string aura = Progression.IsAuraAwakened
                ? $"Aura {player.Aura.Current:0} / {player.Aura.Capacity:0}{(player.Aura.Current >= player.Aura.Capacity * AuraCap ? " — a bench rest goes no further; sleep for the rest" : " — refilling")}\n"
                : "";
            HudGui.DrillPanel("Resting", aura +
                $"Immediate fatigue {f.Immediate:0} (readiness {HudGui.Pct(f.Readiness)})\n" +
                $"Accumulated fatigue {f.Accumulated:0} (adaptation {HudGui.Pct(f.AdaptationEfficiency)}) — clears slowly; rest longer after hard days.\n" +
                (Progression.IsAuraAwakened && !restCounted && startFatigue >= RecoveryTraining.RestMinFatigue
                    ? "<color=#d9a45b>Stay until recovered: this rest trains Recovery Rate.</color>\n" : "") +
                $"<size=11>Rested {restTime:0}s · move or [E] to stand up</size>");
        }
    }
}
