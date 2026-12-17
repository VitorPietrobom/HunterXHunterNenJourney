using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The Hunter's Guide: everything the game teaches, in one place to look it up again — the goal, the training
    /// stations, each Nen technique (and how to unlock the ones not learned yet), Water Divination and the six types,
    /// Jajanken, combat and the hunt. A page of the dashboard; the notice board at the training grounds opens it.
    /// </summary>
    public class HuntersGuide
    {
        readonly struct Entry
        {
            public readonly string title, body, locked;
            public readonly Func<ProgressionService, bool> known;
            /// <summary>For entries about this Hunter (their type, their Hatsu): the text is written when shown.</summary>
            public readonly Func<ProgressionService, string> live;

            public Entry(string title, string body, Func<ProgressionService, bool> known = null, string locked = null,
                Func<ProgressionService, string> live = null)
            {
                this.title = title;
                this.body = body;
                this.known = known;
                this.locked = locked;
                this.live = live;
            }
        }

        readonly struct Chapter
        {
            public readonly string name;
            public readonly Entry[] entries;
            /// <summary>Whether the chapter is listed at all (Nen chapters stay hidden until Nen has been seen).</summary>
            public readonly Func<ProgressionService, bool> visible;

            public Chapter(string name, params Entry[] entries) : this(name, null, entries) { }

            public Chapter(string name, Func<ProgressionService, bool> visible, params Entry[] entries)
            {
                this.name = name;
                this.entries = entries;
                this.visible = visible;
            }

            public bool Visible(ProgressionService p) => visible == null || visible(p);
        }

        static bool Aura(ProgressionService p) => p.IsAuraAwakened;
        static bool NenSeen(ProgressionService p) => Quests.NenKnown(p);
        static bool AntsKnown(ProgressionService p) => Quests.AntsAwake(p);
        static bool Enhancer(ProgressionService p) => p.KnowsInsight(WaterDivination.EnhancerInsight);
        static bool Jajanken(ProgressionService p) => p.KnowsInsight(AuraController.JajankenInsight);

        static readonly Chapter[] Chapters =
        {
            new Chapter("The Path",
                new Entry("Your goal",
                    "Become a Hunter. Train your body at the gyms, test yourself at the arena post, and apply for the Hunter Exam at the " +
                    "booth in town once you're strong enough. The world opens up as you earn it.\n" +
                    "The quest panel at the top right always shows the next step (J opens the quest log)."),
                new Entry("Training stations",
                    "<b>Lift Rack</b> — Strength. Press when the needle is in the green.\n" +
                    "<b>Sprint Course</b> — Speed and Endurance. Hold Shift through the posts.\n" +
                    "<b>Precision Pads</b> — Coordination and Mobility. Reach each glowing pad in time; jump for raised ones.\n" +
                    "<b>[ / ]</b> changes the difficulty. A station that's too easy stops teaching you: raise it."),
                new Entry("Fatigue and rest",
                    "Every session tires you. Tired training teaches less, and pushing an overloaded body builds strain that can lock a " +
                    "station until you recover. Sit on a <b>bench</b> (E) to recover fatigue and heal a little; sleep in a <b>Bed</b> after 18:00 to wake the next morning fully restored."),
                new Entry("Hunter Level",
                    "Beating opponents gives Hunter XP: chimera ants, the King and arena wins. Each level adds +3% max health and +2% damage, " +
                    "and a level-up refills your health and stamina. Training makes you strong; hunting makes you seasoned.")),

            new Chapter("Nen Basics", NenSeen,
                new Entry("Aura stations",
                    "They stand in the <b>Nen grounds</b>, the clearing west of the gym. " +
                    "<b>Aura Mat</b> — aura control (Ten). <b>Ren Circle</b> — aura output (Ren). <b>Gyo Stones</b> — Perception. " +
                    "<b>[ / ]</b> changes the difficulty, like the gyms."),
                new Entry("Aura awakening",
                    "Aura is the life energy leaking from every body. After 3 training sessions, meditate at the <b>Meditation Stone</b> (E) " +
                    "to sense it and hold it. Every Nen technique starts here.",
                    Aura, "Complete 3 training sessions, then meditate at the Meditation Stone."),
                new Entry("Your aura is a daily budget",
                    "Your aura doesn't come back on its own. A night's sleep in a <b>Bed</b> (from 18:00) refills it completely; a rest on a " +
                    "<b>bench</b> brings back up to 40%. Out in the field, stand still in <b>Zetsu</b> and it slowly returns — while you're hidden but defenceless. " +
                    "Holding Ten, Ren and Gyo costs little; Ko and Jajanken cost a lot. Plan your fights, and walk back to rest before a big one.\n" +
                    "<b>Aura Capacity</b> makes the pool bigger; <b>Recovery Rate</b> makes resting and Zetsu refill it faster.",
                    Aura, "Awaken your aura first."),
                new Entry("Ten — press T",
                    "Keep your aura flowing around the body instead of leaking away. A steady shroud that softens hits and slows aura loss. " +
                    "Train it at the Aura Mat.",
                    Aura, "Awaken your aura first."),
                new Entry("Zetsu — press Z",
                    "Seal your aura completely. Opponents lose track of you beyond a few metres, and your next strike is an <b>ambush</b> that " +
                    "ignores guard and staggers. Standing still in Zetsu slowly brings your aura back. But with no aura around you, every hit lands harder.",
                    p => p.KnowsInsight(AuraController.ZetsuInsight),
                    $"Steady your Ten first: Ten mastery {MasteryMilestones.ZetsuUnlockTenMastery:0}."),
                new Entry("Ren — hold R",
                    "Push out more aura than usual. Strikes hit much harder, guard-break and knock back, and weaker opponents hesitate. " +
                    "Ren drains aura quickly and can break under pressure. Train output at the Ren Circle.",
                    Aura, "Awaken your aura first."),
                new Entry("Output — mouse wheel",
                    "Choose how much of your aura you let out, from 10% to 100%. Ten, Ren and Ken cost and give in proportion: " +
                    "held back, your aura lasts far longer and Ren rarely breaks; at full output it is at its strongest and burns at " +
                    "its biggest. How big that is grows with your Max Output, Aura Capacity and Ren mastery.",
                    Aura, "Awaken your aura first."),
                new Entry("Hatsu",
                    "Your own ability: Nen shaped by your type and your will. Gon's is Jajanken (see its chapter).",
                    Jajanken, "Learn Ko, then raise Ren mastery to 50.")),

            new Chapter("Advanced Nen", NenSeen,
                new Entry("Gyo — hold G",
                    "Focus aura into the eyes. You see hidden aura (the Gyo Stones drill), and in a fight Gyo reads an opponent's timing: " +
                    "the exact moment a wind-up lands, and when the next one can start.",
                    p => p.KnowsInsight(AuraController.GyoInsight),
                    $"Ten mastery {MasteryMilestones.GyoUnlockTenMastery:0} and Ren mastery {MasteryMilestones.GyoUnlockRenMastery:0}."),
                new Entry("Ken — Ten + Ren",
                    "Hold Ren while Ten is up: a rooted, all-round defence far sturdier than either alone, with steadier Ren.",
                    p => p.KnowsInsight(AuraController.KenInsight),
                    $"Reach {MasteryMilestones.KenUnlockTenMastery:0} mastery in both Ten and Ren (fight with them up, train at the Aura Mat and Ren Circle)."),
                new Entry("Ko — F with Ren up",
                    "Pour every drop of aura into one fist. Devastating and expensive, and you're defenceless while it's thrown.",
                    p => p.KnowsInsight(AuraController.KoInsight),
                    $"Ren mastery {MasteryMilestones.KoUnlockRenMastery:0} and Max Output {MasteryMilestones.KoUnlockMaxOutput:0} (the Ren Circle).")),

            new Chapter("Water Divination", NenSeen,
                new Entry("The test",
                    "A glass filled to the brim, a leaf floating on top. Cup your hands around it and use Ren: what happens to the water " +
                    "tells you your Nen type. The glass stands beside the Meditation Stone (E, then hold R)."),
                new Entry("Your type",
                    "", Enhancer, "Take the Water Divination test.",
                    p => p.Hunter.nenType == NenType.Enhancer
                        ? "The water rose and spilled over: an Enhancer. You strengthen what you already have: aura-powered strikes (Ren, Ko, " +
                          "your Hatsu) hit 10% harder, and your body heals 50% faster out of combat."
                        : $"{HatsuLibrary.Divination(p.Hunter.nenType)} You are a {p.Hunter.nenType}, and your Hatsu draws on it: +15% power."),
                new Entry("The six types",
                    "<b>Enhancer</b> — the water's volume grows. Strengthens body and objects.\n" +
                    "<b>Transmuter</b> — the water's taste changes. Gives aura properties (electricity, elasticity).\n" +
                    "<b>Emitter</b> — the water's colour changes. Sends aura away from the body.\n" +
                    "<b>Conjurer</b> — impurities appear in the water. Makes objects out of aura.\n" +
                    "<b>Manipulator</b> — the leaf moves. Controls things and living beings.\n" +
                    "<b>Specialist</b> — anything else. Abilities that fit no other type.")),

            new Chapter("Your Hatsu", NenSeen,
                new Entry("The ability", "", p => p.IsCustomHunter && p.Hunter.NenRevealed, "Gon's Hatsu is Jajanken (next chapter). A created Hunter's is written by Kite's interview at their first Water Divination.",
                    p => $"<b>{p.Hunter.hatsuName}</b> ({p.Hunter.nenType}). {p.Hunter.hatsuDescription}\n" +
                         "Learned with Ko and Ren mastery 50; then <b>V</b> uses it and its passives react on their own. Its techniques open up as you master it: " +
                         "<b>1</b> at Hatsu mastery 15, <b>2</b> at 35, <b>3</b> at 60. " +
                         "Before that, <b>Tab → Hatsu → Practice</b> lets you try it on straw dummies for 90 s."),
                new Entry("Under the hood: code", "", p => p.IsCustomHunter && p.Hunter.NenRevealed, "Only for created Hunters, once their Nen is revealed.",
                    p => "Your Hatsu is a Lua script, run safely inside the game. The Hatsu page shows what it does; <b>Advanced</b> there opens the code to change numbers, " +
                         "targets or the whole idea, <b>Check</b> it and <b>Save & use</b>. The page lists everything the nen API can do. " +
                         "Each use can only deal so much power for the aura it costs, so make it clever rather than huge. " +
                         "A script can conjure orbs, walls and zones, bind and mark foes, shield, blink, react to hits and kills, " +
                         "and remember things between sessions. Its print() lines show on the Hatsu page."),
                new Entry("Write it with your own AI", "", p => p.IsCustomHunter, "Only for created Hunters.",
                    p => "On the Hatsu page, <b>Copy the interview prompt</b> and paste it into any AI assistant: it becomes Kite, interviews you " +
                         "and writes a script. Paste the reply back (or drop a .lua file in the Hatsu folder), <b>Check</b>, <b>Save & use</b>, " +
                         "then <b>Practice</b>. If something breaks, <b>Copy output for my AI</b> asks it for a fix.")),
            new Chapter("Jajanken", NenSeen,
                new Entry("The chant — hold V",
                    "\"Saisho wa guu… Jan… Ken…\" The longer you chant, the stronger the hand; finish the chant for a bonus. You're rooted " +
                    "and take extra damage while chanting, and a hit scatters part of the charge — find an opening first. " +
                    "Mastery shortens the chant.",
                    Jajanken, "Learn Ko, then raise Ren mastery to 50."),
                new Entry("Rock (Guu) — release V",
                    "A point-blank punch with everything in it. Breaks guard, staggers and launches; its shockwave hits others nearby for half.",
                    Jajanken, "Learn Jajanken."),
                new Entry("Paper (Paa) — RMB while chanting",
                    "Throw the gathered aura as a ball (22 m). Weaker than Rock, but it reaches; it bursts on impact and catches anyone close.",
                    p => p.GetMastery(TechniqueId.Jajanken) >= MasteryMilestones.JajankenPaper,
                    $"Jajanken mastery {MasteryMilestones.JajankenPaper:0}."),
                new Entry("Scissors (Chii) — LMB while chanting",
                    "Shape the aura into a blade and sweep: an 80° arc out to 4 m that cuts everyone in it.",
                    p => p.GetMastery(TechniqueId.Jajanken) >= MasteryMilestones.JajankenScissors,
                    $"Jajanken mastery {MasteryMilestones.JajankenScissors:0}.")),

            new Chapter("Combat",
                new Entry("Reading a fight",
                    "<color=#ff8a80>Red</color> glow and \"!! ATTACK !!\" — a wind-up: dodge or parry before it lands.\n" +
                    "<color=#ffdd55>Yellow</color> \"OPEN\" — recovering or staggered: punish now.\n" +
                    "<color=#66aaff>Blue</color> \"GUARD\" — blocking: light hits barely land, heavies break it.\n" +
                    "Opponents remember: repeat the same attack and they'll start guarding it."),
                new Entry("Attacks and combos",
                    "<b>LMB</b> light, <b>RMB</b> heavy. A light that connects chains on — up to four hits; end with <b>RMB</b> for a finisher " +
                    "that sends them flying. Press again during the swing. <b>Middle mouse / X</b> locks on to whoever you're looking at; " +
                    "press again to switch to the next one, past the last to let go."),
                new Entry("Defence",
                    "<b>Q</b> blocks (stamina per hit). Tap Q just before a hit lands to <b>parry</b>: the attacker is stunned open. " +
                    "<b>Ctrl</b> dodges; dodging right as a hit lands is a <b>perfect dodge</b>. After either, attack at once for a " +
                    "<b>COUNTER</b>: fast and hard-hitting. A red wind-up marked <color=#ff5040>UNBLOCKABLE</color> crushes any guard — dodge it. " +
                    "Some opponents strike in quick flurries; others keep away and throw stones: close in."),
                new Entry("The arena",
                    "Spar at the arena post (E): Rookie, Sparring Rival, Veteran Hunter, Killua (Godspeed). Choose with [ / ]. Every match is " +
                    "training, and the journal (Tab) breaks down what went wrong.")),

            new Chapter("The Hunt", AntsKnown,
                new Entry("Chimera ant camps",
                    "Four camps in the woods, each a soldier and two grunts, each tougher than the last. An ant notices you within about 8 m — " +
                    "pull them one at a time. Run far enough and it gives up; fall and you wake at the rest bench. Beaten ants return after " +
                    "a while, so camps are good hunting grounds for XP."),
                new Entry("Sneaking",
                    "In Zetsu, ants only notice you up close. Strike one that hasn't seen you for an ambush — only that one wakes."),
                new Entry("The King's castle",
                    "Sealed by Meruem's aura until every camp has fallen once. Inside, the King waits on his throne: fast, armoured, and " +
                    "far beyond any ant. Come with Ken, Ko and Jajanken.")),
        };

        int chapter;
        Vector2 scroll;

        public void Draw(Rect area, ProgressionService p)
        {
            // Chapters down the left as numbered rows (roman numerals in bronze); the chapter on a lintel card beside them.
            const float sidebar = 300f;
            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(sidebar), GUILayout.ExpandHeight(true));
            if (!Chapters[chapter].Visible(p)) chapter = 0;
            string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };
            int shown = 0;
            for (int i = 0; i < Chapters.Length; i++)
            {
                if (!Chapters[i].Visible(p)) continue;
                int known = 0;
                foreach (var e in Chapters[i].entries)
                    if (e.known == null || e.known(p)) known++;
                var row = GUILayoutUtility.GetRect(1f, 50f, GUILayout.ExpandWidth(true));
                bool on = i == chapter;
                if (on)
                {
                    HudGui.Fill(row, HudGui.Raised);
                    HudGui.Fill(new Rect(row.x, row.y, 3f, row.height), HudGui.Bronze);
                }
                string numeral = shown < numerals.Length ? numerals[shown] : (shown + 1).ToString();
                GUI.Label(new Rect(row.x + 16f, row.y, 40f, row.height), numeral,
                    new GUIStyle(HudGui.Header) { fontSize = 17, alignment = TextAnchor.MiddleLeft, normal = { textColor = HudGui.Bronze } });
                GUI.Label(new Rect(row.x + 56f, row.y, row.width - 120f, row.height), Chapters[i].name,
                    new GUIStyle(HudGui.Strong) { fontSize = 16, alignment = TextAnchor.MiddleLeft, normal = { textColor = on ? HudGui.Bone : HudGui.Ash } });
                GUI.Label(new Rect(row.xMax - 70f, row.y, 56f, row.height), $"{known} / {Chapters[i].entries.Length}",
                    new GUIStyle(HudGui.MonoRight) { alignment = TextAnchor.MiddleRight });
                if (HudGui.Button(row, GUIContent.none, GUIStyle.none))
                {
                    chapter = i;
                    scroll = Vector2.zero;
                }
                GUILayout.Space(4);
                shown++;
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Locked entries say how to unlock them.", HudGui.Small);
            GUILayout.EndVertical();

            GUILayout.Space(24);
            GUILayout.BeginVertical(HudGui.CardBox, GUILayout.ExpandHeight(true));
            scroll = GUILayout.BeginScrollView(scroll);
            var current = Chapters[chapter];
            GUILayout.Label(HudGui.Track($"CHAPTER {chapter + 1}"), HudGui.Section);
            GUILayout.Label(HudGui.Track(current.name), new GUIStyle(HudGui.Header) { fontSize = 32 });
            GUILayout.Space(10);
            foreach (var e in current.entries)
            {
                bool known = e.known == null || e.known(p);
                if (known)
                {
                    GUILayout.BeginHorizontal();
                    var d = GUILayoutUtility.GetRect(10f, 22f, GUILayout.Width(10f));
                    HudGui.Diamond(new Rect(d.x, d.y + 6f, 10f, 10f), HudGui.Bronze);
                    GUILayout.Space(8);
                    GUILayout.Label(e.title, new GUIStyle(HudGui.Strong) { fontSize = 17 });
                    GUILayout.EndHorizontal();
                    GUILayout.Label(e.live != null ? e.live(p) : e.body, new GUIStyle(HudGui.Wrap) { fontSize = 16 });
                }
                else
                {
                    GUILayout.BeginVertical(HudGui.InsetBox);
                    GUILayout.Label($"<color={HudGui.BoneHex}>Locked:</color> {e.title}. {e.locked}", HudGui.Small);
                    GUILayout.EndVertical();
                }
                GUILayout.Space(14);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
