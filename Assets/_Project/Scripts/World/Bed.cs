using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A bed: sleep through to the next morning. The screen fades out, the clock jumps to 07:00 and you wake fully
    /// restored (health, stamina, aura, the day's fatigue and part of the accumulated fatigue). Only from the evening
    /// on: in daylight you're not tired enough to sleep. The bench is the short rest; this is the night's sleep.
    /// </summary>
    public class Bed : Interactable
    {
        public const float WakeHour = 7f, EarliestSleep = 18f;

        PlayerContext player;
        float fade;   // 0..1..0 over the sleep
        float timer;
        bool sleeping, restored;

        public override bool IsBusy => sleeping;

        static bool Evening => DayNight.Hours >= EarliestSleep || DayNight.Hours < 5f;

        public override string GetPrompt()
        {
            if (sleeping) return "Sleeping…";
            if (!DayNight.Active) return "[E] Sleep (full recovery)";
            return Evening ? $"[E] Sleep until morning ({WakeHour:00}:00) — full recovery"
                           : $"Bed — you're not tired enough to sleep before {EarliestSleep:00}:00. Rest on a bench instead.";
        }

        public override void Interact(PlayerContext ctx)
        {
            if (sleeping) return;
            if (DayNight.Active && !Evening)
            {
                Session.PushNotice($"It's {DayNight.Clock}. Too early to sleep — come back after {EarliestSleep:00}:00.", 3f);
                return;
            }
            player = ctx;
            sleeping = true;
            restored = false;
            timer = 0f;
            Session.IsResting = true;
            player.Motor.SetLocked(true);
            player.SetPose(PlayerPose.Rest);
        }

        void Update()
        {
            if (!sleeping) return;
            timer += Time.unscaledDeltaTime;
            // Fade out over 1 s, hold 1.2 s while the night passes, fade back in over 1 s.
            fade = timer < 1f ? timer : timer < 2.2f ? 1f : Mathf.Max(0f, 3.2f - timer);
            if (!restored && timer >= 1.4f)
            {
                restored = true;
                Restore();
            }
            if (timer >= 3.2f) Wake();
        }

        void Restore()
        {
            if (DayNight.Active) DayNight.SkipTo(WakeHour);
            player.Health.RestoreFull();
            player.Vitals.RestoreFull();
            Progression.Fatigue.Ease(float.MaxValue, Progression.Fatigue.Accumulated * 0.4f);
            if (Progression.IsAuraAwakened) Progression.SetAuraCurrent(player.Aura.Capacity, player.Aura.Capacity);
        }

        void Wake()
        {
            sleeping = false;
            if (Session != null) Session.IsResting = false;
            if (player != null)
            {
                player.Motor.SetLocked(false);
                player.SetPose(PlayerPose.None);
            }
            player = null;
            Session?.PushNotice(Progression.IsAuraAwakened
                ? "Morning. You wake rested: health, stamina and aura are full."
                : "Morning. You wake rested: health and stamina are full.", 4f);
        }

        protected override void OnDisable()
        {
            if (sleeping) Wake();
            base.OnDisable();
        }

        void OnGUI()
        {
            if (!sleeping || fade <= 0f) return;
            GUI.depth = -1000;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
