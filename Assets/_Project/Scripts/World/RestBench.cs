using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// In-game rest: fast immediate-fatigue recovery, slow accumulated-fatigue recovery, healing — and the only full
    /// aura refill (aura has no passive regeneration; see StatEffects.AuraCapacity). Only active time counts.
    /// </summary>
    public class RestBench : Interactable
    {
        [SerializeField] Transform seatPoint;
        [SerializeField] float healPerSecond = 15f;

        PlayerContext player;
        bool resting;
        float restTime;
        /// <summary>Immediate fatigue when the rest began (a tired rest seen through trains Recovery Rate).</summary>
        float startFatigue;
        bool restCounted;

        public override bool IsBusy => resting;

        public override string GetPrompt() => resting ? "[E] Stand up"
            : Progression.IsAuraAwakened ? "[E] Rest (refills aura; recovers fatigue, health and stamina)" : "[E] Rest (recovers fatigue, health and stamina)";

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
            player.Health.Heal(healPerSecond * Time.deltaTime);
            player.Vitals.RestoreFull();
            if (Progression.IsAuraAwakened)
            {
                var aura = player.Aura;
                float rate = aura.Capacity / StatEffects.RestRefillSeconds(Progression.GetAttribute(AttributeId.RecoveryRate));
                bool wasFull = aura.Current >= aura.Capacity;
                Progression.SetAuraCurrent(aura.Current + rate * Time.deltaTime, aura.Capacity);
                if (!wasFull && aura.Current >= aura.Capacity) Session.PushNotice("Aura fully restored.", 2f);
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
                ? $"Aura {player.Aura.Current:0} / {player.Aura.Capacity:0}{(player.Aura.Current >= player.Aura.Capacity ? " — full" : " — refilling")}\n"
                : "";
            HudGui.DrillPanel("Resting", aura +
                $"Immediate fatigue {f.Immediate:0} (readiness {HudGui.Pct(f.Readiness)})\n" +
                $"Accumulated fatigue {f.Accumulated:0} (adaptation {HudGui.Pct(f.AdaptationEfficiency)}) — clears slowly; rest longer after hard days.\n" +
                (Progression.IsAuraAwakened && !restCounted && startFatigue >= RecoveryTraining.RestMinFatigue
                    ? "<color=#ffc552>Stay until recovered: this rest trains Recovery Rate.</color>\n" : "") +
                $"<size=11>Rested {restTime:0}s · move or [E] to stand up</size>");
        }
    }
}
