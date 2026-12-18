using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Someone in Whale Cove you can talk to. What they say depends on how far you've come (and never mentions Nen
    /// before you know it). Some of them have an errand: talking starts it, and talking again finishes it (the quest
    /// side is in Quests: errand, armwrestle, tomo).
    /// </summary>
    public class Villager : Interactable
    {
        public enum Role { Generic, Fisherman, Captain, Baker, Dockworker, Kid, Elder, Hermit }

        // Story marks the side quests share with Quests.
        public const string BreadGiven = "errand_bread", BreadDelivered = "errand_done";
        public const string GusChallenge = "gus_challenge", GusBeaten = "gus_beaten";
        public const string TomoMet = "tomo_met", TomoTold = "tomo_told";
        public const string HermitMet = "hermit_met", HerbsDelivered = "herbs_delivered";
        public const double GusStrength = 12;

        [SerializeField] Role role;
        [SerializeField] int seed;

        public Role Kind => role;

        Wanderer wanderer;
        bool talking;

        public void Configure(Role r, string name, int s)
        {
            role = r;
            displayName = name;
            seed = s;
            interactRadius = 2.6f;
        }

        void Awake() => wanderer = GetComponent<Wanderer>();

        public override Vector3 Position => transform.position + Vector3.up * 0.6f;
        public override float LabelRange => role == Role.Generic ? 0f : 14f;

        public override string GetPrompt()
        {
            var p = Progression;
            string hint = role switch
            {
                Role.Fisherman when p.HasHeardStory(BreadGiven) && !p.HasHeardStory(BreadDelivered) => "  <color=#d9a45b>(deliver the bread)</color>",
                Role.Dockworker when p.HasHeardStory(GusChallenge) && !p.HasHeardStory(GusBeaten) && p.GetAttribute(AttributeId.Strength) >= GusStrength
                    => "  <color=#d9a45b>(arm-wrestle)</color>",
                Role.Kid when p.HasHeardStory(TomoMet) && !p.HasHeardStory(TomoTold) && p.BestSparringTime("rookie") > 0f
                    => "  <color=#d9a45b>(tell him about the fight)</color>",
                Role.Hermit when p.HasHeardStory(HermitMet) && !p.HasHeardStory(HerbsDelivered) && MoonHerb.Picked(p) >= MoonHerb.Needed
                    => "  <color=#d9a45b>(give him the herbs)</color>",
                _ => "",
            };
            return $"[E] Talk to {displayName}{hint}";
        }

        public override void Interact(PlayerContext player)
        {
            if (talking) return;
            talking = true;
            if (wanderer != null) wanderer.enabled = false;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to, Vector3.up);
            player.Motor.FaceTowards(transform.position);
            bark = null;
            DialogueBox.Play(displayName, Lines(Progression), () =>
            {
                talking = false;
                if (wanderer != null) wanderer.enabled = true;
            }, VoicePitch);
        }

        /// <summary>How their voice sounds when they talk.</summary>
        float VoicePitch => role switch
        {
            Role.Kid => 1.75f,
            Role.Elder => 0.72f,
            Role.Dockworker => 0.66f,
            Role.Fisherman => 0.82f,
            Role.Captain => 0.78f,
            Role.Baker => 1.25f,
            Role.Hermit => 0.68f,
            _ => 0.85f + (seed % 7) * 0.07f,
        };

        // ------------------------------------------------------------------ Barks: a word in passing

        static float nextAnyBark;
        float nextBark;
        string bark;
        float barkUntil;

        void Update()
        {
            var session = GameSession.Instance;
            if (session == null || session.Player == null || session.TitleOpen) return;
            if (bark != null && Time.time > barkUntil) bark = null;
            if (talking || DialogueBox.IsOpen || session.InputBlocked) return;
            if (nextBark == 0f) nextBark = Time.time + 4f + (seed % 9);
            if (Time.time < nextBark || Time.time < nextAnyBark) return;
            float d = Vector3.Distance(session.Player.transform.position, transform.position);
            if (d > 9f || d < 1.2f) return;
            // One voice at a time across the village; each person speaks up only now and then.
            string[] pool = Barks();
            bark = pool[Random.Range(0, pool.Length)];
            barkUntil = Time.time + 3.4f;
            nextBark = Time.time + 18f + Random.Range(0f, 16f);
            nextAnyBark = Time.time + 5f;
            for (int i = 0; i < 3; i++) Invoke(nameof(BarkBlip), 0.08f * i + Random.Range(0f, 0.04f));
        }

        void BarkBlip() => ImpactEffects.Voice(VoicePitch * Random.Range(0.92f, 1.08f));

        string[] Barks()
        {
            bool night = DayNight.Active && DayNight.Daylight < 0.25f;
            switch (role)
            {
                case Role.Fisherman: return night ? new[] { "Night fishing's the best fishing.", "Shh. They bite after dark." }
                                                  : new[] { "Bites are slow today.", "Smell that? Rain later.", "Hana's bread… I could murder a loaf." };
                case Role.Captain: return new[] { "Ferry runs when the sea allows.", "Mind your step on the boards.", "Plenty of hopefuls this season." };
                case Role.Baker: return night ? new[] { "Ovens are cooling…", "Early start tomorrow." }
                                              : new[] { "Bread's still warm!", "Hungry? Try the kitchen stall.", "Flour everywhere, as usual." };
                case Role.Dockworker: return new[] { "Hup! These crates won't lift themselves.", "Think you're strong, kid?", "Heh. Skinny arms." };
                case Role.Kid: return night ? new[] { "Mom says I gotta go home…", "Is that a ghost?!" }
                                            : new[] { "Wanna race?!", "I'm gonna be a Hunter too!", "Hiyaa! Did you see that kick?" };
                case Role.Elder: return new[] { "Hmm. Good posture, at least.", "Slow down, youngster.", "Rest is training too." };
                case Role.Hermit: return night ? new[] { "Hear that? The pack is out.", "Stay by the fire, child." }
                                               : new[] { "Quiet feet, quiet mind.", "The forest talks. Few listen.", "Mind the mushrooms. Not those ones." };
                default: return night ? new[] { "Evening.", "Getting late…", "Lamps are lit — off home soon." }
                                      : new[] { "Lovely day for it.", "Morning!", "Mind the gulls, they steal.", "Training again?", "Fresh air does wonders." };
            }
        }

        void OnGUI()
        {
            if (bark == null) return;
            var session = GameSession.Instance;
            if (session == null || session.TitleOpen || session.Paused || session.DashboardOpen || DialogueBox.IsOpen) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 head = transform.position + Vector3.up * (2.35f * transform.lossyScale.y);
            Vector3 sp = cam.WorldToScreenPoint(head);
            if (sp.z <= 0f || sp.z > 24f) return;
            HudGui.Use();
            var style = new GUIStyle(HudGui.Small) { alignment = TextAnchor.MiddleCenter, fontSize = 13, wordWrap = false };
            var size = style.CalcSize(new GUIContent(bark));
            float fade = Mathf.Clamp01((barkUntil - Time.time) / 0.4f);
            var rect = new Rect(sp.x - size.x / 2f - 10f, Screen.height - sp.y - size.y - 12f, size.x + 20f, size.y + 10f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            HudGui.Panel(rect);
            GUI.Label(rect, bark, style);
            GUI.color = old;
        }

        string[] Lines(ProgressionService p)
        {
            bool licensed = p.HasHeardStory(Quests.Licensed);
            bool nen = Quests.NenKnown(p);
            switch (role)
            {
                case Role.Fisherman:
                    if (p.HasHeardStory(BreadGiven) && !p.HasHeardStory(BreadDelivered))
                    {
                        p.MarkStory(BreadDelivered);
                        return new[]
                        {
                            "Is that Hana's bread? Still warm, too! You're a lifesaver. I've been out here since before dawn.",
                            "Here, take this for your trouble. And a tip: the fish bite best when the tide turns. So do opponents. Wait for them to commit.",
                        };
                    }
                    return licensed
                        ? new[] { "A licensed Hunter, fishing off my pier? Ha! Go on, the whole sea's yours now." }
                        : new[]
                        {
                            "Quiet morning. The whale that gave this cove its name hasn't been seen in years, but I keep looking.",
                            "Training for the Exam? Then eat well. A Grilled Fish Set at the Harbour Kitchen will set you right after a hard session.",
                        };

                case Role.Captain:
                    return licensed
                        ? new[] { "Back again, Hunter? The ferry runs where you need it. Just say where." }
                        : new[]
                        {
                            "The ferry runs to the woods and wherever the Exam's being held this year. Step up to the post when you're ready.",
                            "There's an old hermit out in the Woods, by the lake. Odd fellow, but he knows the wild better than anyone alive. Worth the fare.",
                            "Every year I carry a boatload of hopefuls out. Fewer come back than you'd think. Don't go before you're ready.",
                        };

                case Role.Baker:
                    if (!p.HasHeardStory(BreadGiven))
                    {
                        p.MarkStory(BreadGiven);
                        return new[]
                        {
                            "Oh, perfect timing! Old Kenji's been fishing at the end of the pier since dawn and he's forgotten his lunch again.",
                            "Could you run this loaf out to him? You've got young legs. I'll make sure he pays you for it!",
                        };
                    }
                    return p.HasHeardStory(BreadDelivered)
                        ? new[] { "Kenji says you ran that bread out faster than the gulls could get to it. Thank you, dear." }
                        : new[] { "The bread's for Kenji, at the very end of the pier. Hurry before it goes cold!" };

                case Role.Dockworker:
                    if (p.HasHeardStory(GusBeaten))
                        return new[] { "My arm still aches. You've got a real grip on you. I've been telling everyone at the docks." };
                    if (!p.HasHeardStory(GusChallenge))
                    {
                        p.MarkStory(GusChallenge);
                        return new[]
                        {
                            "You? A Hunter? Hah! I haul nets heavier than you all day. Nobody on this island beats me at arm-wrestling.",
                            $"Tell you what. Get your Strength up to {GusStrength:0}, come back, and we'll see. Beat me and I'll pay you 600 Jenny.",
                        };
                    }
                    if (p.GetAttribute(AttributeId.Strength) >= GusStrength)
                    {
                        p.MarkStory(GusBeaten);
                        HitFeedback.Impact(0.08f, 0.6f);
                        ImpactEffects.Hit(transform.position + Vector3.up * 1.1f, true, false);
                        return new[]
                        {
                            "Alright, elbow on the barrel. Ready... GO!",
                            "Nngh... how are you... this strong...",
                            "...You won. Fair and square. Here's your money. Don't you dare tell the other dockhands.",
                        };
                    }
                    return new[] { $"Still looking a bit thin there. Strength {p.GetAttribute(AttributeId.Strength):0.0}? Come back at {GusStrength:0}. The Lift Rack in the training grounds will get you there." };

                case Role.Hermit:
                    if (!p.HasHeardStory(HermitMet))
                    {
                        p.MarkStory(HermitMet);
                        return new[]
                        {
                            "Hm. A visitor. Few come this far from the landing, and fewer come back the same.",
                            "You want to be a Hunter? Then learn the woods. Start with this: moon-herbs. Pale leaves that glow, brightest after dark.",
                            $"Five of them grow near here — by the old trees and the rocks. Pick all {MoonHerb.Needed} and bring word. My knees aren't what they were.",
                            "And when you've time: walk up to a deer. Close enough to touch. Run and it bolts; walk slow (hold Alt) and it lets you be. Quiet feet, quiet mind.",
                            "One more thing. Don't wander after dark. The wolves don't care how strong you think you are.",
                        };
                    }
                    if (!p.HasHeardStory(HerbsDelivered))
                    {
                        int n = MoonHerb.Picked(p);
                        if (n < MoonHerb.Needed)
                            return new[] { $"{n} of {MoonHerb.Needed} moon-herbs. Look for the glow — by the trees, near the rocks, out past the clearing. Easier at night, if you dare." };
                        p.MarkStory(HerbsDelivered);
                        return new[]
                        {
                            "All five. You've sharp eyes. Good. My tea will be strong tonight.",
                            "Here — something for your trouble. And something better: a secret.",
                            "West, beyond where the ants dug in, the pines close ranks like a wall. There's a gap if you look. Walk through it.",
                        };
                    }
                    if (!p.HasHeardStory(Critter.DeerTouched))
                        return new[] { "Have you reached a deer yet? Walk, don't run: hold Alt and go slow. Let it decide you're harmless." };
                    if (!p.HasHeardStory(SecretGlade.Found))
                        return new[] { "Quiet feet. Good. Now — did you find the glade? West, past the ant mounds, through the pines." };
                    return new[] { "You've learned what the woods had to teach. Come and sit by the fire whenever you like. Mind the wolves." };

                case Role.Kid:
                    if (!p.HasHeardStory(TomoMet))
                    {
                        p.MarkStory(TomoMet);
                        return new[]
                        {
                            "Are you going to be a Hunter? I'm going to be one too, when I'm bigger! The best one ever!",
                            "Have you fought at the arena up in the training grounds? Beat someone and come tell me everything!",
                        };
                    }
                    if (!p.HasHeardStory(TomoTold) && p.BestSparringTime("rookie") > 0f)
                    {
                        p.MarkStory(TomoTold);
                        return new[]
                        {
                            "You won? REALLY? What did you do? Did you dodge? Did you go POW?",
                            "...So you watch for when they wind up, slip aside, then hit back. Wow. I'm going to practise that right now!",
                            "Here, it's all my pocket money. Hunters get paid, right? So it counts!",
                        };
                    }
                    return p.HasHeardStory(TomoTold)
                        ? new[] { "Watch, watch! Wind-up... dodge... POW! I'm getting good, right?" }
                        : new[] { "Did you win a fight at the arena yet? Beat the Rookie at least! Then come tell me!" };

                case Role.Elder:
                    if (nen)
                        return new[]
                        {
                            "So you've seen it too. The power some Hunters carry. My grandfather spoke of a man who could split a boulder with one finger.",
                            "Strength without restraint is just a storm. Be more than a storm.",
                        };
                    if (licensed)
                        return new[] { "A Hunter from Whale Cove. I've lived long enough to see it twice now. Make us proud, child." };
                    return new[]
                    {
                        "Hunters... Long ago a boy from this island left to become one. He became one of the greatest, they say. Never came home, though.",
                        "The Exam takes the strong and spits out the rest. Train your body until it never fails you. Then train some more.",
                    };

                default:
                    string[] pool = licensed
                        ? new[]
                        {
                            "Is that a Hunter License? Can I touch it? ...Just kidding. Mostly.",
                            "Everyone's talking about you. Whale Cove's own Hunter!",
                            "My cousin says Licensed Hunters ride the trains for free. Is that true?",
                        }
                        : new[]
                        {
                            "Lovely weather for the market. The Outfitter just got new running shoes in.",
                            "You're the one training up at the old grounds? I hear the thump of that heavy bag all the way down here!",
                            "The Exam? Bah. My brother tried. He came home with a broken arm and a lot of stories.",
                            "If you're hungry, the Harbour Kitchen does the best grilled fish on the island.",
                            "Don't stay out too late. The lamps don't reach far once the sun goes down.",
                            "Gus at the docks thinks he's the strongest man alive. Someone ought to prove him wrong.",
                        };
                    int pick = Mathf.Abs(seed + (int)(Time.time / 30f)) % pool.Length;
                    return new[] { pool[pick] };
            }
        }
    }
}
