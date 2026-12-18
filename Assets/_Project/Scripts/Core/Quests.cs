using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The quests: things happen in the world (you see Nen used, you grow strong, you hear a rumour) and a quest
    /// appears; its steps complete from what you do; finishing it pays out and opens what comes next. Flags that quests
    /// and the world share are story marks on the save (ProgressionService.MarkStory / HasHeardStory).
    /// Run by QuestTracker; listed in the quest log (J).
    /// </summary>
    public static class Quests
    {
        // Story marks shared by quests and the world.
        public const string SawNen = "saw_nen";
        public const string KiteTaught = "kite_taught";
        public const string AntsArc = "ants_arc";
        public const string Licensed = "licensed";

        // The Hunter Exam's entry bar (the exam itself is tougher). The exam is an optional goal for the strong,
        // not the first thing the game asks of you, so the bar sits well past the early arena ladder.
        public const double ExamStrength = 36, ExamSpeed = 36, ExamEndurance = 36;
        /// <summary>The booth wants proof you can fight: the street tier every applicant must have beaten.</summary>
        public const string ExamFightTier = "rival";
        /// <summary>The ladder fighter the booth's requirement names.</summary>
        public const string ExamFightName = "Sparring Rival";
        /// <summary>Saves made before the exam became a side quest get their quest log moved over once.</summary>
        public const string QuestsV2 = "quests_v2";
        /// <summary>…and the ladder quest's steps renumbered once, when the Pier Boxer and Harbour Champion joined it.</summary>
        public const string QuestsV3 = "quests_v3";
        /// <summary>Training sessions a failed candidate must put in before the booth takes them again.</summary>
        public const int ExamRetrySessions = 4;

        public readonly struct Step
        {
            public readonly Func<ProgressionService, string> text;
            public readonly Func<ProgressionService, bool> done;
            /// <summary>Optional pay-out when this step completes.</summary>
            public readonly long jenny;
            public readonly float xp;

            public Step(Func<ProgressionService, string> text, Func<ProgressionService, bool> done, long jenny = 0, float xp = 0f)
            {
                this.text = text;
                this.done = done;
                this.jenny = jenny;
                this.xp = xp;
            }
        }

        public readonly struct Quest
        {
            public readonly string id, title, summary;
            public readonly bool main;
            public readonly Func<ProgressionService, bool> trigger;
            public readonly Step[] steps;
            public readonly long jenny;
            public readonly float xp;

            public Quest(string id, string title, bool main, string summary, Func<ProgressionService, bool> trigger, Step[] steps,
                long jenny = 0, float xp = 0f)
            {
                this.id = id;
                this.title = title;
                this.main = main;
                this.summary = summary;
                this.trigger = trigger;
                this.steps = steps;
                this.jenny = jenny;
                this.xp = xp;
            }
        }

        static string Bar(double value, double target) => $"{Math.Min(value, target):0.0}/{target:0}";

        public static bool ReadyForExam(ProgressionService p) =>
            p.GetAttribute(AttributeId.Strength) >= ExamStrength && p.GetAttribute(AttributeId.Speed) >= ExamSpeed
                                                                 && p.GetAttribute(AttributeId.Endurance) >= ExamEndurance
                                                                 && p.BestSparringTime(ExamFightTier) > 0f;

        static bool AnyCampCleared() => Encounter.All.Exists(e => !e.IsBoss && e.Cleared);
        static bool KingDown() => Encounter.All.Exists(e => e.IsBoss && e.Cleared);

        public static readonly Quest[] All =
        {
            new Quest("start", "A Nobody from Whale Cove", true,
                "Nobody here knows your name. Build a body worth something, then prove it at the fighting post.",
                p => true, new[]
                {
                    new Step(p => "Walk up the road from the harbour to the training grounds above the village.",
                        p => p.HasHeardStory(Opening.ReachedYard) || p.TrainingSessions > 0),
                    new Step(p => "Your first workout: the Lift Rack in the gym shed. Press E to start, then press Space each time the needle crosses the green.",
                        p => p.TrainingSessions >= 1, xp: 10f),
                    new Step(p => $"Train at the hometown gyms: the Lift Rack, the Sprint Course or the Precision Pads ({Math.Min(p.TrainingSessions, 3)}/3 sessions).",
                        p => p.TrainingSessions >= 3, xp: 20f),
                    new Step(p => "Your first real fight: beat the Rookie at the arena post in the training grounds.",
                        p => p.BestSparringTime("rookie") > 0f, jenny: 300, xp: 10f),
                }, xp: 40f),

            new Quest("street", "Climbing the Ladder", true,
                "The arena post takes all comers. Every fighter you beat proves something, and pays. The ones at the top are said to fight like nothing human.",
                p => p.BestSparringTime("rookie") > 0f, new[]
                {
                    new Step(p => "Beat the Rookie at the arena post.", p => p.BestSparringTime("rookie") > 0f),
                    new Step(p => "Beat the Dock Brawler (choose opponents at the post with [ and ] ). Slow and heavy: dodge, then hit back.",
                        p => p.BestSparringTime("brawler") > 0f, jenny: 400, xp: 10f),
                    new Step(p => "Beat the Street Scrapper. Fast and slippery: watch for the glint and punish the miss.",
                        p => p.BestSparringTime("scrapper") > 0f, jenny: 400, xp: 10f),
                    new Step(p => "Beat the Harbour Lookout. He keeps away and throws stones: sidestep, close in, and corner him.",
                        p => p.BestSparringTime("thrower") > 0f, jenny: 450, xp: 12f),
                    new Step(p => "Beat the Pier Boxer. He covers up against everything: wait for his flurry, hit him as he recovers, and don't throw the same attack twice.",
                        p => p.BestSparringTime("boxer") > 0f, jenny: 500, xp: 15f),
                    new Step(p => "Beat the Sparring Rival.", p => p.BestSparringTime("rival") > 0f, jenny: 600, xp: 20f),
                    new Step(p => "Beat the Harbour Champion, the best fighter on the island. Dodge the red wind-ups; a guard won't hold them.",
                        p => p.BestSparringTime("champion") > 0f, jenny: 800, xp: 25f),
                    new Step(p => NenKnown(p) ? "Beat the Veteran Hunter." : "Beat the Veteran Hunter. A licensed Hunter, they say, whose blows don't land like a normal fist.",
                        p => p.BestSparringTime("veteran") > 0f, jenny: 1200, xp: 40f),
                    new Step(p => NenKnown(p) ? "Beat the Elite Nen User." : "Beat the Elite at the arena post.", p => p.BestSparringTime("elite") > 0f, jenny: 3000, xp: 80f),
                }),

            new Quest("hunter", "The Hunter Exam", false,
                "Hunters go where no one else can. The exam lets in only the strongest, and most who try never pass. A License opens doors, but you don't need one to grow strong.",
                p => p.BestSparringTime("scrapper") > 0f || ReadyForExam(p) || p.HasHeardStory(Licensed), new[]
                {
                    new Step(p => $"Get strong enough to apply — Strength {Bar(p.GetAttribute(AttributeId.Strength), ExamStrength)}, " +
                                  $"Speed {Bar(p.GetAttribute(AttributeId.Speed), ExamSpeed)}, Endurance {Bar(p.GetAttribute(AttributeId.Endurance), ExamEndurance)}, and beat the {ExamFightName} at the arena post" +
                                  (p.BestSparringTime(ExamFightTier) > 0f ? " (done)." : "."),
                        p => ReadyForExam(p) || p.HasHeardStory(Licensed), xp: 60f),
                    new Step(p => "Apply at the registration booth in the village plaza, then pass the Hunter Exam. Most candidates fail: if you do, train and try again.",
                        p => p.HasHeardStory(Licensed), jenny: 5000),
                }, xp: 300f),

            new Quest("oddjobs", "Odd Jobs", false,
                "The board by the plaza posts deliveries all day. The pay is small, but it's money, and it keeps your legs honest.",
                p => p.TrainingSessions >= 1, new[]
                {
                    new Step(p => $"Run deliveries from the odd-jobs board in the plaza ({Math.Min(p.State.deliveriesDone, 3)}/3).",
                        p => p.State.deliveriesDone >= 3, jenny: 200, xp: 15f),
                    new Step(p => $"Become the village's fastest courier: {Math.Min(p.State.deliveriesDone, 10)}/10 deliveries.",
                        p => p.State.deliveriesDone >= 10, jenny: 600, xp: 30f),
                }),

            new Quest("fishing", "Gone Fishing", false,
                "There's a quiet spot on the pier where the old fishermen cast their lines. Patience pays — sometimes literally.",
                p => p.TrainingSessions >= 1, new[]
                {
                    new Step(p => $"Catch fish from the pier ({Math.Min(p.State.fishCaught, 3)}/3).", p => p.State.fishCaught >= 3, jenny: 150, xp: 10f),
                    new Step(p => $"Catch {Math.Min(p.State.fishCaught, 6)}/6 fish in all. The fishermen whisper about a Moon Eel that only bites at night.",
                        p => p.State.fishCaught >= 6, jenny: 300, xp: 20f),
                }),

            new Quest("crossing", "Across the Water", false,
                "The ferry at the end of the pier sails to the Woods. The captain says an old hermit lives out there by the lake, and that he knows things no gym can teach.",
                p => p.BestSparringTime("brawler") > 0f || p.HasHeardStory(Villager.HermitMet), new[]
                {
                    new Step(p => "Take the ferry at the end of the pier to the Woods (500 Jenny). Arena wins and odd jobs pay for the trip.",
                        p => Areas.Current == Areas.Woods || p.HasHeardStory(Villager.HermitMet), xp: 10f),
                    new Step(p => "Find the hermit's camp by the lake in the Woods. Mind the wolves after dark.",
                        p => p.HasHeardStory(Villager.HermitMet)),
                }, jenny: 300, xp: 15f),

            new Quest("hermit", "Moon-Herbs for the Hermit", false,
                "The hermit who lives by the lake in the woods wants five moon-herbs: pale plants that glow, brightest after dark.",
                p => p.HasHeardStory(Villager.HermitMet), new[]
                {
                    new Step(p => $"Find and pick the moon-herbs in the woods ({MoonHerb.Picked(p)}/{MoonHerb.Needed}). Look for the glow.",
                        p => MoonHerb.Picked(p) >= MoonHerb.Needed),
                    new Step(p => "Tell the hermit by the lake.", p => p.HasHeardStory(Villager.HerbsDelivered)),
                }, jenny: 800, xp: 25f),

            new Quest("quietfeet", "Quiet Feet", false,
                "The hermit says a Hunter should be able to walk right up to a deer without it bolting.",
                p => p.HasHeardStory(Villager.HermitMet), new[]
                {
                    new Step(p => "Creep up to a deer in the woods until you could touch it. Hold Alt to walk slowly when close.",
                        p => p.HasHeardStory(Critter.DeerTouched)),
                }, jenny: 500, xp: 20f),

            new Quest("glade", "The Hidden Glade", false,
                "West in the woods, past the ant mounds, the pines close ranks like a wall. The hermit says there's a gap.",
                p => p.HasHeardStory(Villager.HerbsDelivered), new[]
                {
                    new Step(p => "Find the hidden glade in the western woods.", p => p.HasHeardStory(SecretGlade.Found)),
                }, xp: 20f),

            new Quest("errand", "A Loaf for the Pier", false,
                "Hana the baker's husband has been fishing since dawn without his lunch. Somebody with young legs should run it out to him.",
                p => p.HasHeardStory(Villager.BreadGiven), new[]
                {
                    new Step(p => "Take Hana's bread to Kenji, fishing at the very end of the pier.", p => p.HasHeardStory(Villager.BreadDelivered)),
                }, jenny: 250, xp: 10f),

            new Quest("armwrestle", "Stronger Than Gus", false,
                "Gus the dockworker says nobody on the island can beat him at arm-wrestling. He's offered 600 Jenny to anyone who can.",
                p => p.HasHeardStory(Villager.GusChallenge), new[]
                {
                    new Step(p => $"Build your Strength to {Villager.GusStrength:0} ({Bar(p.GetAttribute(AttributeId.Strength), Villager.GusStrength)}). The Lift Rack is the place.",
                        p => p.GetAttribute(AttributeId.Strength) >= Villager.GusStrength),
                    new Step(p => "Arm-wrestle Gus down by the harbour crates.", p => p.HasHeardStory(Villager.GusBeaten)),
                }, jenny: 600, xp: 20f),

            new Quest("tomo", "Tomo's Hero", false,
                "Tomo, a village kid, wants to be a Hunter more than anything, and wants to hear about a real fight.",
                p => p.HasHeardStory(Villager.TomoMet), new[]
                {
                    new Step(p => "Beat the Rookie at the arena post in the training grounds.", p => p.BestSparringTime("rookie") > 0f),
                    new Step(p => "Tell Tomo about the fight. He runs around the village plaza.", p => p.HasHeardStory(Villager.TomoTold)),
                }, jenny: 400, xp: 15f),

            new Quest("nen", "A Power You Don't Understand", true,
                "That fighter was wrapped in something you could almost see — and their blows hit like nothing natural. What was that?",
                p => p.HasHeardStory(SawNen) || p.HasHeardStory(Licensed) || p.IsAuraAwakened, new[]
                {
                    new Step(p => "Find someone who understands that power. A stranger in a white hat has been watching the fights.",
                        p => p.HasHeardStory(KiteTaught) || p.IsAuraAwakened),
                    new Step(p => p.TrainingSessions < 3
                            ? $"Condition your body first ({p.TrainingSessions}/3 sessions), then meditate at the Meditation Stone in the Nen grounds, west of the gym."
                            : "Meditate at the Meditation Stone in the Nen grounds, west of the gym, to awaken your aura.",
                        p => p.IsAuraAwakened),
                }, xp: 80f),

            new Quest("type", "What Kind of Nen User?", false,
                "Every Nen user leans one way. Kite says a glass of water and a leaf can tell you which.",
                p => p.IsAuraAwakened, new[]
                {
                    new Step(p => p.Hunter.NenRevealed
                            ? "Water Divination: the glass beside the Meditation Stone, in the Nen grounds. Press E, then hold Ren (R)."
                            : "Water Divination: the glass beside the Meditation Stone, in the Nen grounds. Kite will interview you first — what comes out is your Nen type and your own Hatsu.",
                        p => p.KnowsInsight(WaterDivination.EnhancerInsight)),
                }, xp: 40f),

            new Quest("principles", "The Principles of Nen", false,
                "Ten, Ren, Zetsu, Gyo — and what grows out of them when you master them.",
                p => p.KnowsInsight(WaterDivination.EnhancerInsight), new[]
                {
                    new Step(p => $"Learn Ken: Ten (T) and Ren (R) mastery 25 each (Ten {p.GetMastery(TechniqueId.Ten):0}, Ren {p.GetMastery(TechniqueId.Ren):0}).",
                        p => p.KnowsInsight(AuraController.KenInsight), xp: 40f),
                    new Step(p => $"Learn Ko: Ren mastery 40 and Max Output 18 (Ren {p.GetMastery(TechniqueId.Ren):0}, Max Output {p.GetAttribute(AttributeId.MaxOutput):0.0}).",
                        p => p.KnowsInsight(AuraController.KoInsight), xp: 60f),
                    new Step(p => $"Learn your Hatsu ({(p.IsCustomHunter ? p.Hunter.hatsuName : "Jajanken")}): Ren mastery 50 (Ren {p.GetMastery(TechniqueId.Ren):0}).",
                        p => p.KnowsInsight(AuraController.JajankenInsight), xp: 100f),
                }, jenny: 2000),

            new Quest("ants", "Rumours from the Woods", true,
                "Hunters have gone missing in the woods outside town. Kite has been tracking something there.",
                p => p.HasHeardStory(Licensed) || (p.IsAuraAwakened && p.BestSparringTime("veteran") > 0f) || AnyCampCleared(), new[]
                {
                    new Step(p => "Talk to Kite — he's heard something about the woods.", p => p.HasHeardStory(AntsArc) || AnyCampCleared()),
                    new Step(p => $"Clear the Chimera Ant camps in the woods ({Encounter.SquadCount() - Encounter.SquadsLeft()}/{Encounter.SquadCount()}).",
                        p => Encounter.SquadCount() > 0 && Encounter.SquadsLeft() == 0, jenny: 4000),
                    new Step(p => "The seal on the castle to the north is broken. Defeat the King.", p => KingDown()),
                }, jenny: 20000, xp: 0f),
        };

        /// <summary>
        /// Moves a save from the old quest log (where the Hunter Exam was the opening main quest, five steps long) to
        /// the current one: the opening steps now live in "start", the exam is a two-step side quest. Runs once per
        /// save; nothing is paid twice.
        /// </summary>
        public static void Migrate(ProgressionService p)
        {
            MigrateV2(p);
            if (p.HasHeardStory(QuestsV3)) return;
            p.MarkStory(QuestsV3);
            // The ladder had Rookie, Brawler, Scrapper, Lookout, Rival (4), Veteran (5), Elite (6). The Boxer came in at 4
            // and the Champion at 6: anyone already past the Rival skips both rather than being sent back down.
            var street = Entry(p, "street");
            if (street != null && !street.done && street.step >= 5) street.step += 2;
        }

        /// <summary>Saves from before the current quest log: brings them up to date in one go.</summary>
        public static void MarkCurrent(ProgressionService p)
        {
            p.MarkStory(QuestsV2);
            p.MarkStory(QuestsV3);
        }

        static void MigrateV2(ProgressionService p)
        {
            if (p.HasHeardStory(QuestsV2)) return;
            p.MarkStory(QuestsV2);
            var old = Entry(p, "hunter");
            if (old == null) return; // a brand-new save: nothing to move

            // The opening: done as far as the old quest got, never paid again.
            if (Entry(p, "start") == null)
            {
                var start = Find("start").Value;
                var entry = new QuestEntry { id = "start" };
                while (entry.step < start.steps.Length && start.steps[entry.step].done(p)) entry.step++;
                entry.done = entry.step >= start.steps.Length;
                p.State.quests.Add(entry);
            }

            // The exam: old steps 3 (entry bar) and 4 (pass) are the side quest's 0 and 1.
            if (old.done) old.step = 2;
            else if (Find("hunter").Value.trigger(p)) old.step = Math.Max(0, old.step - 3);
            else p.State.quests.Remove(old); // not on the cards yet: it starts again when the time comes
        }

        public static Quest? Find(string id)
        {
            foreach (var q in All)
                if (q.id == id) return q;
            return null;
        }

        public static QuestEntry Entry(ProgressionService p, string id) => p.State.quests.Find(e => e.id == id);

        /// <summary>The quest is running (started, not finished) and on this step.</summary>
        public static bool AtStep(ProgressionService p, string id, int step)
        {
            var e = Entry(p, id);
            return e != null && !e.done && e.step == step;
        }

        public static bool IsActive(ProgressionService p, string id)
        {
            var e = Entry(p, id);
            return e != null && !e.done;
        }

        public static bool IsDone(ProgressionService p, string id)
        {
            var e = Entry(p, id);
            return e != null && e.done;
        }

        /// <summary>The ant camps and the castle only exist once the rumour has been followed (or for old saves that fought them).</summary>
        public static bool AntsAwake(ProgressionService p) => p.HasHeardStory(AntsArc) || AnyCampCleared();

        /// <summary>
        /// Whether the player knows Nen exists: they've seen it used, met Kite, hold a license or already use it.
        /// Until then the game shows no Nen at all (no stations, guide chapters, aura stats or controls).
        /// </summary>
        public static bool NenKnown(ProgressionService p) => KitePresent(p);

        /// <summary>Kite is around once you've seen Nen (or already use it).</summary>
        public static bool KitePresent(ProgressionService p) => p.HasHeardStory(SawNen) || p.HasHeardStory(KiteTaught)
                                                                || p.HasHeardStory(Licensed) || p.IsAuraAwakened;
    }
}
