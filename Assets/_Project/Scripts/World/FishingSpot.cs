using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A quiet spot on the pier to fish from: a small reading-and-timing game that pays in Jenny. Cast with E, wait for
    /// the float to dip, strike with Space inside the window, then reel: hold Space to raise the line marker and keep it
    /// inside the fish's moving zone until the catch bar fills. Bigger fish move faster in narrower zones; the moon eel
    /// only bites at night.
    /// </summary>
    public class FishingSpot : Interactable
    {
        enum Phase { Idle, Waiting, Bite, Reeling }

        readonly struct Fish
        {
            public readonly string name;
            public readonly int jenny;
            public readonly float weight, zone, speed;
            public readonly bool nightOnly;
            public Fish(string name, int jenny, float weight, float zone, float speed, bool nightOnly = false)
            {
                this.name = name; this.jenny = jenny; this.weight = weight; this.zone = zone; this.speed = speed; this.nightOnly = nightOnly;
            }
        }

        static readonly Fish[] Catches =
        {
            new Fish("Sardine", 30, 5f, 0.34f, 0.35f),
            new Fish("Mackerel", 60, 3f, 0.27f, 0.55f),
            new Fish("Sea Bream", 120, 1.5f, 0.22f, 0.8f),
            new Fish("Whale Cove Grouper", 220, 0.6f, 0.18f, 1.05f),
            new Fish("Moon Eel", 400, 1.2f, 0.16f, 1.3f, nightOnly: true),
        };

        [SerializeField] float waterY = -0.45f;
        [SerializeField] float castDistance = 4.5f;

        PlayerContext player;
        Phase phase;
        float timer, zoneCentre, zoneSeed, marker, markerSpeed, progress;
        Fish fish;
        Transform bobber;
        Vector3 bobberRest;

        public override bool IsBusy => phase != Phase.Idle;
        /// <summary>The spot itself sits on the deck (the player is placed there); its label floats above.</summary>
        public override Vector3 Position => transform.position + Vector3.up * 1f;

        public override string GetPrompt() => phase switch
        {
            Phase.Idle => "[E] Fish (cast a line — Space to strike and reel)",
            Phase.Reeling => "Hold Space to raise the marker into the fish's zone   [E] let go",
            _ => "Wait for the float to dip, then press Space   [E] reel in",
        };

        public override void Interact(PlayerContext ctx)
        {
            if (phase != Phase.Idle) { Stop(phase == Phase.Reeling ? "You let the line go." : null); return; }
            player = ctx;
            player.Motor.SetLocked(true);
            Vector3 flat = transform.forward; flat.y = 0f;
            player.Motor.Teleport(transform.position, Quaternion.LookRotation(flat).eulerAngles.y);
            if (bobber == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Float";
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = Vector3.one * 0.16f;
                go.GetComponent<Renderer>().material.color = new Color(0.95f, 0.25f, 0.2f);
                bobber = go.transform;
            }
            bobberRest = transform.position + flat.normalized * castDistance;
            bobberRest.y = waterY + 0.04f;
            bobber.position = bobberRest;
            bobber.gameObject.SetActive(true);
            ImpactEffects.Throw();
            Wait();
        }

        void Wait()
        {
            phase = Phase.Waiting;
            bool night = DayNight.Active && DayNight.IsNight;
            timer = Random.Range(night ? 2.5f : 3.5f, night ? 7f : 9f);
        }

        void Update()
        {
            if (phase == Phase.Idle) return;
            if (player == null || player.Input.Move.sqrMagnitude > 0.25f) { Stop(null); return; }
            var input = player.Input;
            float dt = Time.deltaTime;
            timer -= dt;
            float bob = Mathf.Sin(Time.time * 2.2f) * 0.02f;
            switch (phase)
            {
                case Phase.Waiting:
                    bobber.position = bobberRest + Vector3.up * bob;
                    if (input.DrillPrimaryPressed)
                    {
                        Session.PushNotice("Too early: the splash scared the fish off. Wait for the float to dip.", 2.5f);
                        ImpactEffects.TrainingMiss();
                        Wait();
                    }
                    else if (timer <= 0f)
                    {
                        phase = Phase.Bite;
                        timer = 0.85f;
                        fish = Pick();
                        ImpactEffects.TrainingStep(bobberRest, 0);
                    }
                    break;
                case Phase.Bite:
                    bobber.position = bobberRest + Vector3.down * 0.12f + Vector3.up * (Mathf.Sin(Time.time * 30f) * 0.03f);
                    if (input.DrillPrimaryPressed) StartReel();
                    else if (timer <= 0f)
                    {
                        Session.PushNotice("It nibbled and got away. Strike the moment the float dips.", 2.5f);
                        Wait();
                    }
                    break;
                case Phase.Reeling:
                    Reel(dt, input.DrillPrimaryHeld);
                    bobber.position = bobberRest + Vector3.down * 0.06f + new Vector3(Mathf.Sin(Time.time * 7f), 0f, Mathf.Cos(Time.time * 5f)) * 0.08f;
                    break;
            }
        }

        Fish Pick()
        {
            bool night = DayNight.Active && DayNight.IsNight;
            float total = 0f;
            foreach (var f in Catches) if (!f.nightOnly || night) total += f.weight;
            float r = Random.value * total;
            foreach (var f in Catches)
            {
                if (f.nightOnly && !night) continue;
                r -= f.weight;
                if (r <= 0f) return f;
            }
            return Catches[0];
        }

        void StartReel()
        {
            phase = Phase.Reeling;
            timer = 14f;
            progress = 0.3f;
            marker = 0.2f;
            markerSpeed = 0f;
            zoneSeed = Random.value * 100f;
            ImpactEffects.TrainingHit(bobberRest, 0.6f);
        }

        void Reel(float dt, bool held)
        {
            // The fish's zone wanders; the marker has a little weight: holding Space lifts it, letting go drops it.
            zoneCentre = Mathf.Lerp(fish.zone / 2f, 1f - fish.zone / 2f, Mathf.PerlinNoise(zoneSeed, Time.time * fish.speed));
            markerSpeed += (held ? 2.4f : -2.2f) * dt;
            markerSpeed = Mathf.Clamp(markerSpeed, -1.1f, 1.1f);
            marker += markerSpeed * dt;
            if (marker < 0f || marker > 1f) { marker = Mathf.Clamp01(marker); markerSpeed = 0f; }
            bool inside = Mathf.Abs(marker - zoneCentre) <= fish.zone / 2f;
            progress += (inside ? 0.16f : -0.11f) * dt;
            if (progress >= 1f) Catch();
            else if (progress <= 0f) Stop($"The {fish.name.ToLowerInvariant()} slipped the hook.");
            else if (timer <= 0f) Stop("The line went slack. It got away.");
        }

        void Catch()
        {
            var p = Progression;
            p.State.jenny += fish.jenny;
            p.State.fishCaught++;
            Encounter.GrantXp(2f + fish.jenny / 60f, transform.position);
            ImpactEffects.TrainingComplete(bobberRest, 1f);
            Stop($"You caught a {fish.name}! Sold at the market for {fish.jenny} Jenny.");
        }

        void Stop(string notice)
        {
            if (notice != null) Session?.PushNotice(notice, 3f);
            phase = Phase.Idle;
            if (bobber != null) bobber.gameObject.SetActive(false);
            if (player != null) player.Motor.SetLocked(false);
            player = null;
        }

        protected override void OnDisable()
        {
            if (phase != Phase.Idle) Stop(null);
            base.OnDisable();
        }

        void OnDestroy()
        {
            if (bobber != null) Destroy(bobber.gameObject);
        }

        void OnGUI()
        {
            if (phase == Phase.Idle || Session.InputBlocked) return;
            if (phase != Phase.Reeling)
            {
                HudGui.DrillPanel("Fishing", phase == Phase.Bite
                    ? "<color=#ffc552><b>The float dips — STRIKE! (Space)</b></color>"
                    : (DayNight.Active && DayNight.IsNight ? "Night fishing: something rarer bites after dark.\n" : "") +
                      "Watch the float. Press Space the moment it dips.\n<size=11>Move or [E] to stop</size>");
                return;
            }
            var meter = HudGui.DrillPanel($"Reeling in: {fish.name}", "Hold Space to raise the marker, let go to drop it. Keep it inside the green zone.", 46f);
            var track = new Rect(meter.x, meter.y, meter.width, 18f);
            HudGui.Fill(track, new Color(0f, 0f, 0f, 0.45f));
            HudGui.Fill(new Rect(track.x + (zoneCentre - fish.zone / 2f) * track.width, track.y, fish.zone * track.width, track.height), new Color(0.3f, 0.85f, 0.45f, 0.75f));
            HudGui.Fill(new Rect(track.x + marker * track.width - 2f, track.y - 3f, 4f, track.height + 6f), new Color(1f, 0.82f, 0.35f));
            HudGui.Bar(new Rect(meter.x, meter.y + 26f, meter.width, 14f), progress, new Color(0.35f, 0.65f, 1f), "Catch");
        }
    }
}
