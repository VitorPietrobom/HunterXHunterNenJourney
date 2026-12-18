using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Kite, the player's mentor: Ging's student, a Hunter tracking the Chimera Ants. He tells the story in beats that
    /// unlock with progress (awakening, Water Divination, the first fights, the castle, the King), marks a new beat with
    /// "!" over his head, and otherwise points at the next goal. He greets a new player as soon as the game starts.
    /// </summary>
    public class Mentor : Interactable
    {
        const string Name = "Kite";
        const float LookRadius = 9f;

        readonly struct Beat
        {
            public readonly string id;
            public readonly Func<ProgressionService, bool> ready;
            public readonly string[] lines;

            public Beat(string id, Func<ProgressionService, bool> ready, params string[] lines)
            {
                this.id = id;
                this.ready = ready;
                this.lines = lines;
            }
        }

        /// <summary>Whether Kite's story beat <paramref name="id"/> has come up for this save (for tests).</summary>
        public static bool BeatReady(string id, ProgressionService p)
        {
            foreach (var beat in Beats)
                if (beat.id == id) return beat.ready(p);
            return false;
        }

        static readonly Beat[] Beats =
        {
            // "nen_intro", not the old "intro": saves that heard his old opening greeting must still hear this.
            new Beat("nen_intro", Quests.KitePresent,
                "You saw it, didn't you? That fighter was wrapped in something, and every blow landed harder than it should have.",
                "It's called Nen. Everyone leaks a little life energy — aura — all the time. A few people learn to hold it, push it, shape it. The rest never notice.",
                "I'm Kite. Hunter. And you're Gon — Ging's kid. I found your father once, back when I was about your age.",
                "If you want to learn it: condition your body first — the lift, the sprints, the pads. Then go to the clearing west of the gym — the Nen grounds — sit at the Meditation Stone and feel what's leaking out of you. I'll show you how."),
            new Beat("awakened", p => p.IsAuraAwakened,
                "You felt it, didn't you? That warmth, like steam coming off your skin. That's your aura. Most people never notice it.",
                "Keep it close with Ten — press T. Push it out with Ren, hold R, and every punch carries it. Once your Ten is steady you'll learn to shut it off completely: Zetsu.",
                "One more thing. Your aura doesn't refill itself while you're out there. A night's sleep gets it all back; a bench only takes the edge off. Later, Zetsu will let it trickle back out in the field.",
                "Before anything else, though: there's a glass of water by the stone. Hold Ren over it. What the water does tells you what kind of Nen user you are."),
            new Beat("enhancer", p => p.KnowsInsight(WaterDivination.EnhancerInsight),
                "The water spilled over. An Enhancer — of course you are. Simple, straightforward, and you hit hard. Like father, like son.",
                "Enhancers make what they already have stronger: your fists, your body, even your healing. Train Ren at the circle and Ten on the mat until they're second nature.",
                "Then prove it in the arena. Beat the Sparring Rival. A real fight teaches what drills can't — watch for the red wind-up, dodge or parry it, and punish the opening."),
            new Beat("hunt", p => Quests.IsActive(p, "ants") || Quests.AntsAwake(p),
                "Hunters have been going missing in the woods outside town. I've been tracking what's taking them. Chimera Ants — and they're not like any ant you know.",
                "There are four ant camps in the woods around us. Don't charge in — get close to one and only that one will notice you. Pull them apart. Fight them one at a time.",
                "Go in with Zetsu and you can land the first blow before they even know you're there. And if it goes badly, run. Living to train another day is part of the job."),
            new Beat("first_camp", p => Encounter.All.Exists(e => !e.IsBoss && e.Cleared),
                "You cleared a camp. I saw the trees shake from here.",
                "The ones further out are tougher. They'll come back too, if you leave them alone long enough — good hunting, if you need it.",
                "Keep pushing your Ren. When it's strong enough, you'll learn to pour everything into one fist. That's Ko. After that… we'll see what kind of Hatsu you build."),
            new Beat("jajanken", p => p.KnowsInsight(AuraController.JajankenInsight),
                "Rock, paper, scissors? Ha! Only you would turn a children's game into a technique.",
                "It suits you, though. Rock to break, Paper to reach, Scissors to cut through a crowd. Keep using it and the chant will get faster, and the other hands will come."),
            new Beat("gate", p => Encounter.SquadCount() > 0 && Encounter.SquadsLeft() == 0,
                "The seal on the castle is gone. Every camp has fallen, and the King knows it.",
                "Listen to me, Gon. What's waiting in there isn't like anything you've fought. Fast, armoured, and he doesn't hesitate.",
                "Come with everything: Ken to take the hits, Ko and Jajanken to answer them. And come back alive. That's an order."),
            new Beat("king", p => Encounter.All.Exists(e => e.IsBoss && e.Cleared),
                "You actually did it. The King…",
                "When I first met you, I thought you'd need years. You needed something else — the stubbornness to keep getting up.",
                "There's always a stronger opponent somewhere. But today, you're a real Hunter. Ging would be proud. I am too.",
                "Though… something tells me he isn't gone for good. If you ever want to test yourself again, the castle gate will answer."),
        };

        /// <summary>A created Hunter hears these instead ({name}, {type} and {hatsu} are filled in).</summary>
        static readonly System.Collections.Generic.Dictionary<string, string[]> CustomLines = new System.Collections.Generic.Dictionary<string, string[]>
        {
            ["nen_intro"] = new[]
            {
                "You saw it, didn't you? That fighter was wrapped in something, and every blow landed harder than it should have.",
                "It's called Nen. Everyone leaks a little life energy — aura — all the time. A few people learn to hold it, push it, shape it. The rest never notice.",
                "I'm Kite. Hunter. You must be {name} — I've seen you training.",
                "If you want to learn it: condition your body first — the lift, the sprints, the pads. Then go to the clearing west of the gym — the Nen grounds — sit at the Meditation Stone and feel what's leaking out of you. I'll show you how.",
            },
            ["enhancer"] = new[]
            {
                "So you're a{an} {type}. I had a feeling. The water never lies.",
                "Your type is the direction your aura wants to flow. Train with it, not against it, and your Hatsu will grow from it.",
                "You won't be able to use {hatsu} for real until your Ren is much stronger. But nothing stops you from rehearsing it. Tab, Hatsu, Practice — I'll set up some straw dummies.",
                "Then prove it in the arena. Beat the Sparring Rival. A real fight teaches what drills can't — watch for the red wind-up, dodge or parry it, and punish the opening.",
            },
            ["jajanken"] = new[]
            {
                "{hatsu}… I've never seen anything like it. It's yours — no one else could have made it.",
                "And if it isn't quite right yet, change it. A Hatsu grows with its user. You'll find it in your notes: Tab, then Hatsu.",
                "V is the heart of it. If you've given it more moves, they're on 1, 2 and 3 — and whatever reacts on its own will do so without asking you.",
                "Use it often. The more you master it, the more it can do.",
            },
            ["king"] = new[]
            {
                "You actually did it. The King…",
                "When I first met you, I thought you'd need years. You needed something else — the stubbornness to keep getting up.",
                "There's always a stronger opponent somewhere. But today, you're a real Hunter, {name}. I'm proud of you.",
                "Though… something tells me he isn't gone for good. If you ever want to test yourself again, the castle gate will answer.",
            },
            ["returning"] = new[]
            {
                "You must be {name}. I'm Kite — I've been watching you train for a while now.",
                "You've come a long way on your own. There are Chimera Ants in these woods, and something behind them that worries me. I could use someone like you.",
                "Come talk to me whenever you need a push in the right direction. And the board behind me has everything you've learned written down.",
            },
        };

        string[] Lines(string id, string[] gon)
        {
            var p = Progression;
            if (!p.IsCustomHunter || !CustomLines.TryGetValue(id, out var lines)) return gon;
            var h = p.Hunter;
            string an = h.nenType == NenType.Enhancer ? "n" : "";
            return System.Array.ConvertAll(lines, l => l.Replace("{name}", h.name).Replace("{type}", h.nenType.ToString())
                .Replace("{an}", an).Replace("{hatsu}", h.hatsuName));
        }

        [SerializeField] Animator animator;
        Quaternion restRotation;
        bool greeted;
        bool shown = true;

        /// <summary>Kite only turns up once you've seen Nen; until then he and his prompt are gone.</summary>
        void Show(bool on)
        {
            if (on == shown) return;
            shown = on;
            foreach (Transform child in transform) child.gameObject.SetActive(on);
            foreach (var c in GetComponents<Collider>()) c.enabled = on;
            if (on) { if (!All.Contains(this)) All.Add(this); }
            else All.Remove(this);
        }

        public void Configure(Animator model) => animator = model;

        void Start()
        {
            restRotation = transform.rotation;
            displayName = Name;
        }

        Beat? Pending()
        {
            var p = Progression;
            foreach (var beat in Beats)
                if (beat.ready(p) && !p.HasHeardStory(beat.id)) return beat;
            return null;
        }

        void Update()
        {
            var session = Session;
            if (session == null || session.Player == null) return;
            Show(Quests.KitePresent(Progression));
            if (!shown) return;
            displayName = Pending() != null ? $"{Name}  <color=#d9a45b>(!)</color>" : Name;

            // The first time you walk up to him, he speaks first.
            if (!greeted && !session.TitleOpen && !session.InputBlocked && !Progression.HasHeardStory("nen_intro")
                && Vector3.Distance(session.Player.transform.position, transform.position) < 6f)
            {
                greeted = true;
                Talk();
            }

            // Turn to face the player when they're near; otherwise look back out over the grounds.
            Vector3 to = session.Player.transform.position - transform.position;
            to.y = 0f;
            var target = to.magnitude < LookRadius && to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : restRotation;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 240f * Time.deltaTime);
        }

        public override string GetPrompt() => Pending() != null ? $"[E] Talk to {Name} — he has something to tell you" : $"[E] Talk to {Name}";

        public override void Interact(PlayerContext player)
        {
            if (Time.unscaledTime - DialogueBox.ClosedAt < 0.3f) return; // the key that closed the last line
            Talk();
        }

        void Talk()
        {
            var p = Progression;
            var beat = Pending();
            if (beat == null)
            {
                DialogueBox.Play(Name, new[] { Advice(p) });
                return;
            }

            if (beat.Value.id == "nen_intro" && Beats[1].ready(p))
            {
                // An old save meeting Kite for the first time: skip the beginner's speech and the beats already lived.
                foreach (var b in Beats)
                    if (b.ready(p)) p.MarkStory(b.id);
                p.MarkStory(Quests.KiteTaught);
                if (p.HasHeardStory("hunt")) p.MarkStory(Quests.AntsArc);
                DialogueBox.Play(Name, Lines("returning", new[]
                {
                    "So you're Gon. Ging's kid. I'm Kite — I've been watching you train for a while now.",
                    "You've come a long way on your own. There are Chimera Ants in these woods, and something behind them that worries me. I could use someone like you.",
                    "Come talk to me whenever you need a push in the right direction. And the board behind me has everything you've learned written down.",
                }));
                return;
            }
            p.MarkStory(beat.Value.id);
            // Story beats that move quests along: meeting him explains Nen; the hunt beat wakes the woods.
            if (beat.Value.id == "nen_intro") p.MarkStory(Quests.KiteTaught);
            if (beat.Value.id == "hunt") p.MarkStory(Quests.AntsArc);
            DialogueBox.Play(Name, Lines(beat.Value.id, beat.Value.lines));
        }

        static string Advice(ProgressionService p)
        {
            var q = QuestTracker.Tracked(p, out var entry);
            string next = q != null ? q.Value.steps[entry.step].text(p) : PrototypeHUD.NextGoal(p);
            return "Here's what I'd do next: " + char.ToLower(next[0]) + next.Substring(1);
        }
    }
}
