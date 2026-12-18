using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace HunterAwakening.Tests
{
    public class ProgressionMathTests
    {
        [Test]
        public void ResponseMultiplier_MatchesCurveAtReferencePoints()
        {
            // A0 = 10, C = 100, p = 2 (GDD §6.2). Note: the GDD's "0.45 at 100" is approximate; the formula gives 0.55.
            Assert.AreEqual(1.0, ProgressionMath.ResponseMultiplier(10, 10, 100, 2), 1e-9);
            Assert.AreEqual(1.0 / 1.81, ProgressionMath.ResponseMultiplier(100, 10, 100, 2), 1e-9);
            Assert.AreEqual(1.0 / 16.21, ProgressionMath.ResponseMultiplier(400, 10, 100, 2), 1e-9);
        }

        [Test]
        public void AttributeGain_IsPositiveAndDiminishing_WithNoHardCap()
        {
            double previous = double.MaxValue;
            foreach (double a in new[] { 10.0, 50, 100, 400, 1000, 1e6 })
            {
                double gain = ProgressionMath.AttributeGain(a, 1.0, 2.0, 10, 100, 2);
                Assert.Greater(gain, 0.0, $"gain must stay positive at {a}");
                Assert.Less(gain, previous);
                previous = gain;
            }
        }

        [Test]
        public void AttributeGain_IsZeroForInvalidStimulus()
        {
            Assert.AreEqual(0.0, ProgressionMath.AttributeGain(10, 0, 2, 10, 100, 2));
            Assert.AreEqual(0.0, ProgressionMath.AttributeGain(10, -5, 2, 10, 100, 2));
            Assert.AreEqual(0.0, ProgressionMath.AttributeGain(10, double.NaN, 2, 10, 100, 2));
        }

        [Test]
        public void EffectiveStimulus_ClampsEveryFactor()
        {
            Assert.AreEqual(1.5, ProgressionMath.EffectiveStimulus(5, 99, 3, 2, 7), 1e-9);
            Assert.AreEqual(0.0, ProgressionMath.EffectiveStimulus(-1, 1, 1, 1, 1));
            Assert.AreEqual(0.0, ProgressionMath.EffectiveStimulus(1, double.NaN, 1, 1, 1));
        }

        [Test]
        public void MasteryGain_SlowsNear100_ButContinuesBeyond()
        {
            float early = ProgressionMath.MasteryGain(0, 1, 4, 1.5f);
            float late = ProgressionMath.MasteryGain(90, 1, 4, 1.5f);
            float beyond = ProgressionMath.MasteryGain(150, 1, 4, 1.5f);
            Assert.Greater(early, late);
            Assert.Greater(beyond, 0f);
            Assert.AreEqual(0f, ProgressionMath.MasteryGain(50, 0, 4, 1.5f));
        }

        [Test]
        public void Readiness_StaysInRange()
        {
            Assert.AreEqual(1f, ProgressionMath.Readiness(0, 1.5f), 1e-6f);
            Assert.AreEqual(0f, ProgressionMath.Readiness(100, 1.5f), 1e-6f);
            Assert.AreEqual(0f, ProgressionMath.Readiness(500, 1.5f), 1e-6f);
            Assert.AreEqual(1f, ProgressionMath.Readiness(-20, 1.5f), 1e-6f);
            Assert.AreEqual(1f, ProgressionMath.Readiness(float.NaN, 1.5f), 1e-6f);
        }

        [Test]
        public void AuraCost_NeverNegativeOrInfinite()
        {
            Assert.AreEqual(10f / ProgressionMath.MinEfficiency, ProgressionMath.AuraCost(10, 1, 0), 1e-4f);
            Assert.AreEqual(10f / ProgressionMath.MinEfficiency, ProgressionMath.AuraCost(10, 1, -3), 1e-4f);
            Assert.AreEqual(0f, ProgressionMath.AuraCost(-10, 1, 1));
            Assert.AreEqual(0f, ProgressionMath.AuraCost(10, -1, 1));
            Assert.IsFalse(float.IsInfinity(ProgressionMath.AuraCost(10, 1, float.NaN)));
        }

        [Test]
        public void StatEffects_StayFiniteForHugeAttributes()
        {
            const double huge = 1e12;
            Assert.LessOrEqual(StatEffects.SprintSpeed(huge), 32f);
            Assert.LessOrEqual(StatEffects.JumpHeight(huge), 8f);
            Assert.Less(StatEffects.DamageReduction(huge), 1f);
            Assert.IsFalse(float.IsInfinity(StatEffects.StrengthDamageFactor(huge)));
        }

        [Test]
        public void Ren_BecomesUnstableWhenOutputOutpacesControl()
        {
            Assert.AreEqual(0f, StatEffects.RenOverdrive(10, 10));
            Assert.AreEqual(0f, StatEffects.RenOverdrive(20, 40), "control ahead of output means no overdrive");
            Assert.Greater(StatEffects.RenBreakChance(60, 10, 0), StatEffects.RenBreakChance(10, 10, 0));
            Assert.Greater(StatEffects.RenLeakage(60, 10, 0), StatEffects.RenLeakage(10, 10, 0));
            Assert.Less(StatEffects.RenBreakChance(60, 10, 100), StatEffects.RenBreakChance(60, 10, 0), "Ren mastery steadies it");
            Assert.LessOrEqual(StatEffects.RenBreakChance(1e9, 10, 0), 0.7f);
            Assert.GreaterOrEqual(StatEffects.RenBreakChance(10, 1e9, 1000), 0.03f);
        }

        [Test]
        public void Jajanken_HandsAndCombosScale()
        {
            Assert.Less(StatEffects.JajankenPaperFactor, StatEffects.JajankenScissorsFactor, "Paper trades power for range");
            Assert.Less(StatEffects.JajankenScissorsFactor, 1f, "Rock is the strongest hand");
            Assert.Greater(StatEffects.ComboDamageMultiplier(1, false), StatEffects.ComboDamageMultiplier(0, false));
            Assert.Greater(StatEffects.ComboDamageMultiplier(2, true), StatEffects.ComboDamageMultiplier(2, false), "the finisher hits hardest");
            Assert.Less(MasteryMilestones.JajankenPaper, MasteryMilestones.JajankenScissors);
        }

        [Test]
        public void NenStrikes_LeanOnAuraMoreThanMuscle()
        {
            Assert.AreEqual(1f, StatEffects.NenStrikeStrengthFactor(10), 1e-4f, "no bonus at baseline strength");
            Assert.Less(StatEffects.NenStrikeStrengthFactor(90), StatEffects.StrengthDamageFactor(90));
            Assert.Greater(StatEffects.NenStrikeStrengthFactor(90), 1f, "strength still helps");
        }

        [Test]
        public void Jajanken_PowerGrowsWithTheChantAndMastery()
        {
            Assert.Less(StatEffects.JajankenChargeTime(100f), StatEffects.JajankenChargeTime(0f), "mastery shortens the chant");
            Assert.Greater(StatEffects.JajankenDamageMultiplier(0.9f, 10, 0f), StatEffects.JajankenDamageMultiplier(0.5f, 10, 0f));
            Assert.Greater(StatEffects.JajankenDamageMultiplier(1f, 10, 0f), StatEffects.JajankenDamageMultiplier(0.99f, 10, 0f) * 1.2f,
                "completing the chant adds the vow's burst");
            Assert.Greater(StatEffects.JajankenDamageMultiplier(1f, 10, 100f), StatEffects.JajankenDamageMultiplier(1f, 10, 0f));
            Assert.LessOrEqual(StatEffects.JajankenDamageMultiplier(1f, 1e9, 1e6f), 9f);
        }

        [Test]
        public void AuraPower_GrowsWithTrainingAndIsCapped()
        {
            Assert.AreEqual(1f, StatEffects.AuraPower(10, 10, 0), 1e-4f);
            Assert.Greater(StatEffects.AuraPower(40, 10, 0), StatEffects.AuraPower(10, 10, 0), "Max Output enlarges the aura");
            Assert.Greater(StatEffects.AuraPower(10, 40, 0), StatEffects.AuraPower(10, 10, 0), "Aura Capacity enlarges the aura");
            Assert.Greater(StatEffects.AuraPower(10, 10, 60), StatEffects.AuraPower(10, 10, 0), "Ren mastery enlarges the aura");
            Assert.Greater(StatEffects.AuraPower(2500, 2500, 100), 5f, "a hunter in the thousands burns several times a beginner's size");
            Assert.LessOrEqual(StatEffects.AuraPower(1e9, 1e9, 1000), StatEffects.MaxAuraPower);
            Assert.Greater(StatEffects.AuraPower(5000, 5000, 100), StatEffects.AuraPower(2000, 2000, 100) * 1.3f,
                "5,000 must read clearly bigger than 2,000");
        }

        [Test]
        public void Ren_BodyEnhancementIsCapped()
        {
            Assert.Greater(StatEffects.RenSpeedMultiplier(10), 1f);
            Assert.LessOrEqual(StatEffects.RenSpeedMultiplier(1e9), 1.35f);
            Assert.LessOrEqual(StatEffects.RenAttackSpeedMultiplier(1e9), 1.25f);
            Assert.Less(StatEffects.RenMovingDrainMultiplier(200), StatEffects.RenMovingDrainMultiplier(10), "Sustained Output cuts moving drain");
        }

        [Test]
        public void ZetsuAndGyo_ScaleWithMasteryAndPerception()
        {
            Assert.Less(StatEffects.ZetsuDetectionRange(100), StatEffects.ZetsuDetectionRange(0), "mastery lets you hide closer");
            Assert.Greater(StatEffects.GyoParryBonus(60), StatEffects.GyoParryBonus(10));
            Assert.LessOrEqual(StatEffects.GyoParryBonus(1e9), 0.15f);
            Assert.LessOrEqual(StatEffects.GyoDodgeBonus(1e9), 0.08f);
            Assert.Less(StatEffects.GyoDrain(100), StatEffects.GyoDrain(0));
        }

        [Test]
        public void KenAndKo_AreStrongButBounded()
        {
            Assert.Less(StatEffects.KenDamageTakenMultiplier(10, 10, 0), StatEffects.RenDamageTakenMultiplier(10), "Ken out-defends Ren");
            Assert.GreaterOrEqual(StatEffects.KenDamageTakenMultiplier(1e9, 1e9, 1000), 0.2f);
            Assert.LessOrEqual(StatEffects.KoDamageMultiplier(1e9), 4f);
            Assert.Less(StatEffects.KoAuraCost(100f), StatEffects.KoAuraCost(0f), "Ko mastery cuts the cost");
        }

        [Test]
        public void Ren_DefenceIsStrongerThanTenAndBounded()
        {
            Assert.Less(StatEffects.RenDamageTakenMultiplier(10), StatEffects.TenDamageMultiplier(10, 0));
            Assert.GreaterOrEqual(StatEffects.RenDamageTakenMultiplier(1e9), 0.3f);
            Assert.LessOrEqual(StatEffects.RenKnockback(1e9), 8f);
            Assert.LessOrEqual(StatEffects.RenStagger(1e9), 0.9f);
        }
    }

    public class ProgressionServiceTests
    {
        ExerciseDefinition definition;
        ProgressionConfig config;

        [SetUp]
        public void SetUp()
        {
            config = ProgressionConfig.CreateRuntimeDefault();
            definition = ScriptableObject.CreateInstance<ExerciseDefinition>();
            definition.id = "test";
            definition.displayName = "Test";
            definition.targets = new List<AttributeTarget> { new AttributeTarget { attribute = AttributeId.Strength, specificity = 1f } };
            definition.fatigueCost = 20f;
            definition.minCompletionForAdaptation = 0.3f;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(definition);
            Object.DestroyImmediate(config);
        }

        static ExerciseOutcome Good() => new ExerciseOutcome { completion = 1f, quality = 0.9f, intensity = 1f, readiness = 1f };

        [Test]
        public void GoodSession_RaisesTargetAttribute_AndAddsFatigue()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            var report = p.ApplyExercise(definition, Good());
            Assert.Greater(p.GetAttribute(AttributeId.Strength), 10.0);
            Assert.Greater(p.Fatigue.Immediate, 0f);
            Assert.IsTrue(report.adapted);
            Assert.AreEqual(1, p.TrainingSessions);
        }

        [Test]
        public void Interview_AlwaysWritesAValidHatsu()
        {
            var rng = new System.Random(7);
            var types = new System.Collections.Generic.HashSet<NenType>();
            for (int run = 0; run < 200; run++)
            {
                var picks = new System.Collections.Generic.List<int>();
                foreach (var q in HatsuLibrary.Interview) picks.Add(rng.Next(q.answers.Length));
                var hunter = new HunterProfile { custom = true, name = "Test" + run };
                HatsuLibrary.Author(hunter, picks);
                types.Add(hunter.nenType);
                Assert.IsTrue(HatsuRuntime.Validate(hunter.hatsuSource, out var meta, out var error), $"{hunter.nenType} '{hunter.hatsuName}': {error}");
                Assert.AreEqual(hunter.hatsuName, meta.name);
            }
            Assert.GreaterOrEqual(types.Count, 5, "the interview reaches most of the six types");
        }

        [Test]
        public void HatsuPage_ExplainsEveryMoveInPlainWords()
        {
            // Kite's Hatsu says what each move does, in its own words.
            var rng = new System.Random(3);
            for (int run = 0; run < 60; run++)
            {
                var picks = new System.Collections.Generic.List<int>();
                foreach (var q in HatsuLibrary.Interview) picks.Add(rng.Next(q.answers.Length));
                var hunter = new HunterProfile { custom = true, name = "How" + run };
                HatsuLibrary.Author(hunter, picks);
                Assert.IsTrue(HatsuRuntime.Validate(hunter.hatsuSource, out var meta, out var error), error);
                Assert.IsFalse(string.IsNullOrEmpty(meta.how), $"{hunter.hatsuName}: V has no how");
                foreach (var m in HatsuExplain.Moves(meta, hunter.hatsuSource))
                {
                    StringAssert.DoesNotContain("nen.", m.how, $"{hunter.hatsuName}: {m.name}");
                    StringAssert.DoesNotContain("try it on the practice dummies", m.how, $"{hunter.hatsuName}: {m.name} wasn't explained");
                }
            }

            // A script with no how: the comment above the move, a banner as its name, else what its code calls.
            const string src = @"hatsu = { name = 'Old', type = 'Enhancer', cost = 30, cooldown = 4 }
-- Leap at the nearest foe and smash them into the ground.
function hatsu.activate(power)
  local f = nen.nearest(10)
  if not f then nen.cancel() return end
  nen.dash(f) nen.strike(f, 2)
end

-- ===========
-- PASSIVE: IRON SKIN
-- ===========

function hatsu.on_hurt(info)
  nen.shield(1, 2)
end
";
            Assert.IsTrue(HatsuRuntime.Validate(src, out var old, out var err), err);
            var moves = HatsuExplain.Moves(old, src);
            Assert.AreEqual("Leap at the nearest foe and smash them into the ground.", moves[0].how);
            Assert.AreEqual("Iron Skin", moves[1].name);
            StringAssert.Contains("shield", moves[1].how);

            // A technique whose activate names a function defined elsewhere is read from that function, not from
            // whatever function happens to follow its entry (here the charge looks).
            const string named = @"hatsu = { name = 'Named', type = 'Conjurer', cost = 30, cooldown = 4 }
function hatsu.activate(power) nen.strike(nen.nearest(5), 1) end
-- KEY 1: SAFE HAVEN
local function safe_haven(power)
  nen.conjure({ shape = 'dome', at = 'me', seconds = 5 })
  nen.shield(20, 5)
  nen.heal(10)
end
hatsu.techniques = {
  { name = 'Safe Haven', cost = 45, cooldown = 14, activate = safe_haven },
}
function hatsu.on_charge(progress, name)
  nen.effect('ring', { at = 'me' })
end
";
            Assert.IsTrue(HatsuRuntime.Validate(named, out var namedMeta, out err), err);
            var haven = HatsuExplain.Moves(namedMeta, named)[1];
            Assert.AreEqual("Safe Haven", haven.name);
            StringAssert.Contains("dome", haven.how);
            StringAssert.Contains("shield", haven.how);
            StringAssert.Contains("heals", haven.how);
        }

        [Test]
        public void Stats_AreComparedToRealThings()
        {
            Assert.AreEqual("As fast as an Olympic sprinter", StatComparisons.Describe(AttributeId.Speed, 50, out var next));
            Assert.IsNotNull(next);
            Assert.IsNotNull(StatComparisons.Describe(AttributeId.Strength, 10, out _));
            Assert.IsNotNull(StatComparisons.Describe(AttributeId.Speed, 5000, out var none));
            Assert.IsNull(none, "the top rung has nothing after it");
        }

        [Test]
        public void Interview_ReadsYourOwnAura()
        {
            var rng = new System.Random(11);
            var colours = new System.Collections.Generic.Dictionary<NenType, System.Collections.Generic.HashSet<string>>();
            float minTemper = 1f, maxTemper = 0f;
            for (int run = 0; run < 150; run++)
            {
                var picks = new System.Collections.Generic.List<int>();
                foreach (var q in HatsuLibrary.Interview) picks.Add(rng.Next(q.answers.Length));
                var hunter = new HunterProfile { custom = true, name = "Aura" + run };
                HatsuLibrary.Author(hunter, picks);

                // The script carries the aura, and saving it gives the Hunter that aura.
                StringAssert.Contains("aura = { color = '#", hunter.hatsuSource);
                Assert.IsTrue(HatsuRuntime.Validate(hunter.hatsuSource, out var meta, out var error), error);
                Assert.IsTrue(meta.auraColor.HasValue && meta.auraTemper.HasValue && meta.auraSize.HasValue);
                var other = new HunterProfile { custom = true };
                HatsuLibrary.ApplyAura(other, meta);
                Assert.AreEqual(ColorUtility.ToHtmlStringRGB(hunter.auraColor), ColorUtility.ToHtmlStringRGB(other.auraColor));
                Assert.AreEqual(hunter.auraTemper, other.auraTemper, 1e-4f);
                Assert.That(hunter.auraSize, Is.InRange(0.8f, 1.25f));
                StringAssert.Contains(" aura, ", HatsuLibrary.AuraReading(hunter.auraColor, hunter.auraTemper, hunter.auraSize));

                if (!colours.ContainsKey(hunter.nenType)) colours[hunter.nenType] = new System.Collections.Generic.HashSet<string>();
                colours[hunter.nenType].Add(ColorUtility.ToHtmlStringRGB(hunter.auraColor));
                minTemper = Mathf.Min(minTemper, hunter.auraTemper);
                maxTemper = Mathf.Max(maxTemper, hunter.auraTemper);
            }
            // Two people of the same type don't share one preset colour, and tempers range from calm to wild.
            foreach (var kv in colours) if (kv.Key != NenType.Specialist) Assert.Greater(kv.Value.Count, 3, kv.Key + " auras all look alike");
            Assert.Less(minTemper, 0.45f);
            Assert.Greater(maxTemper, 0.6f);

            StringAssert.StartsWith("A deep violet aura, calm and steady", HatsuLibrary.AuraReading(new Color(0.45f, 0.2f, 0.62f), 0.2f, 0.85f));
            StringAssert.Contains("wild", HatsuLibrary.AuraReading(new Color(1f, 0.4f, 0.1f), 0.9f, 1.2f));

            // A script of the player's own can set it too.
            string own = "hatsu = { name = 'X', aura = { color = '#A17BE8', temper = 0.3, size = 1.1 } }\nfunction hatsu.activate(power) end\n";
            Assert.IsTrue(HatsuRuntime.Validate(own, out var m2, out var e2), e2);
            Assert.AreEqual("A17BE8", ColorUtility.ToHtmlStringRGB(m2.auraColor.Value));
            Assert.AreEqual(1.1f, m2.auraSize.Value, 1e-4f);
        }

        [Test]
        public void HatsuScripts_PastedOnWindows_DontGainBlankLines()
        {
            // A Windows paste can arrive as \r\r\n; the editor drew each stray \r as an extra line.
            Assert.AreEqual("a\nb\nc", HatsuLibrary.Newlines("a\r\r\nb\r\nc"));
            Assert.AreEqual("x = 1\ny = 2", HatsuLibrary.CleanPasted("x = 1\r\r\ny = 2\r\n"));
            var state = new PlayerState();
            state.hunter.hatsuSource = "-- one\r\r\n-- two";
            state.Sanitize(); // saves written before the fix are repaired on load
            Assert.AreEqual("-- one\n-- two", state.hunter.hatsuSource);
        }

        [Test]
        public void Enemies_HaveVariedMovesAndTheKingGrowsByPhase()
        {
            // Everyone keeps the plain strike; the tougher fighters know more, and no move is repeated in a set.
            foreach (var id in new[] { "rookie", "brawler", "scrapper", "thrower", "rival", "veteran", "elite", "wolf", "ant_soldier", "ant_grunt", "king", "exam_beast", "examinee", "unknown" })
            {
                var set = EnemyMoves.For(id);
                Assert.Contains(EnemyMove.Strike, set, id);
                Assert.AreEqual(set.Length, set.Distinct().Count(), id);
            }
            Assert.Greater(EnemyMoves.For("veteran").Length, EnemyMoves.For("rookie").Length);
            Assert.IsFalse(EnemyMoves.For("rookie").Any(EnemyMoves.IsNen), "a rookie has no Nen to throw");
            Assert.IsTrue(EnemyMoves.IsNen(EnemyMove.Blast) && EnemyMoves.IsNen(EnemyMove.Ken) && !EnemyMoves.IsNen(EnemyMove.Lunge));

            // The King learns his tail and his aura at phase 2, the leap at 3.
            Assert.IsFalse(EnemyMoves.KingPhase(1).Contains(EnemyMove.Sweep));
            Assert.IsTrue(EnemyMoves.KingPhase(2).Contains(EnemyMove.Sweep) && EnemyMoves.KingPhase(2).Contains(EnemyMove.Blast));
            Assert.IsTrue(EnemyMoves.KingPhase(3).Contains(EnemyMove.Slam));

            // Each special move has its own wind-up label and a reuse delay, so fights don't repeat one trick.
            foreach (EnemyMove m in System.Enum.GetValues(typeof(EnemyMove)))
            {
                Assert.IsFalse(string.IsNullOrEmpty(EnemyMoves.Label(m, false)));
                Assert.Greater(EnemyMoves.WindUp(m), 0.5f, m.ToString());
                if (m != EnemyMove.Strike && m != EnemyMove.Roar) Assert.Greater(EnemyMoves.Cooldown(m), 0f, m.ToString());
            }
        }

        [Test]
        public void HatsuAura_AColourThatComesOutEmptyIsAnError()
        {
            // A colour variable defined below the hatsu table is still nil when the table is built.
            string late = "hatsu = { name = 'X', aura = { color = VIOLET } }\nlocal VIOLET = '#A17BE8'\nfunction hatsu.activate(power) end\n";
            Assert.IsFalse(HatsuRuntime.Validate(late, out _, out var error));
            StringAssert.Contains("above the hatsu table", error);
            string bad = "hatsu = { name = 'X', aura = { color = 'not a colour' } }\nfunction hatsu.activate(power) end\n";
            Assert.IsFalse(HatsuRuntime.Validate(bad, out _, out error));
            string early = "local VIOLET = '#A17BE8'\nhatsu = { name = 'X', aura = { color = VIOLET } }\nfunction hatsu.activate(power) end\n";
            Assert.IsTrue(HatsuRuntime.Validate(early, out var meta, out error), error);
            Assert.AreEqual("A17BE8", ColorUtility.ToHtmlStringRGB(meta.auraColor.Value));
        }

        [Test]
        public void Interview_IsAboutThePersonNotTheirPowers()
        {
            var topics = new System.Collections.Generic.HashSet<string>();
            foreach (var q in HatsuLibrary.Interview)
            {
                topics.Add(q.topic);
                foreach (var text in new[] { q.text }.Concat(q.answers.Select(a => a.text)))
                    foreach (var word in new[] { "power", "fight", "weapon", "abilit", "hatsu", "nen" })
                        StringAssert.DoesNotContain(word, text.ToLowerInvariant(), $"'{text}' asks about powers, not the person");
                foreach (var a in q.answers) Assert.IsFalse(string.IsNullOrEmpty(a.read), $"Kite reads something into '{a.text}'");
            }
            Assert.GreaterOrEqual(topics.Count, 10, "it covers many parts of their life");

            // The kind of Hatsu comes from the whole person: a crowd-lover's reaches many; a quiet one's doesn't.
            int Find(int q, string start) => System.Array.FindIndex(HatsuLibrary.Interview[q].answers, a => a.text.StartsWith(start));
            var picks = new System.Collections.Generic.List<int>(new int[HatsuLibrary.Interview.Length]);
            picks[0] = Find(0, "A big crowd");
            HatsuLibrary.ScoreType(picks, out var traits);
            Assert.IsTrue(traits.Contains("group"), "a crowd-lover's Hatsu reaches many");
            picks[0] = Find(0, "One or two");
            HatsuLibrary.ScoreType(picks, out traits);
            Assert.IsFalse(traits.Contains("group"), "a small circle's Hatsu stays on one");
            Assert.IsTrue(traits.Contains("vow_duel"), "the vow comes from what they'd never do");

            var type = HatsuLibrary.ScoreType(picks, out _);
            string reading = HatsuLibrary.Reading(picks, type);
            StringAssert.Contains(type.ToString(), reading, "Kite names the type he read");
            Assert.Greater(reading.Length, 40, "and says what he saw");
        }

        [Test]
        public void ShieldStyle_IsWrittenIntoTheShieldCalls()
        {
            string src = "function a() nen.shield(45, 5) end\n" +
                         "function b() nen.shield(20, 3, { look = 'dome', pulse = 0.1, parts = { { shape = 'sphere', size = 0.2 } } }) end\n" +
                         "-- nen.shield(1, 1) in a comment stays\n" +
                         "function c() nen.shield(10) end\n";
            Assert.AreEqual(3, ShieldStyle.Calls(src).Count);
            Assert.AreEqual("bubble", ShieldStyle.Read(src).look, "the first shield says nothing: the default");

            var style = new ShieldStyle.Style { look = "wall", size = 1.3f, color = "#5ee6ff", glow = 1.2f, opacity = 0.5f };
            string written = ShieldStyle.Apply(src, style);
            StringAssert.Contains("nen.shield(45, 5, { look = 'wall', size = 1.3, color = '#5ee6ff', glow = 1.2, opacity = 0.5 })", written);
            StringAssert.Contains("nen.shield(10, 6, { look = 'wall'", written);
            StringAssert.Contains("-- nen.shield(1, 1) in a comment stays", written);
            // The second keeps its own pulse and parts (and their size), with the new look in front.
            StringAssert.Contains("pulse = 0.1", written);
            StringAssert.Contains("parts = { { shape = 'sphere', size = 0.2 } }", written);
            StringAssert.DoesNotContain("'dome'", written);

            var back = ShieldStyle.Read(written);
            Assert.AreEqual("wall", back.look);
            Assert.AreEqual(1.3f, back.size, 1e-4f);
            Assert.AreEqual("#5ee6ff", back.color);
            Assert.AreEqual(0.5f, back.opacity, 1e-4f);
            Assert.AreEqual(written, ShieldStyle.Apply(written, back), "styling it again the same way changes nothing");

            // Every shield look is one the runtime knows.
            foreach (var look in new[] { "bubble", "aura", "dome", "wall", "buckler" })
                CollectionAssert.Contains(HatsuRuntime.ShieldLooks, look);
        }

        [Test]
        public void AiInterview_SettlesTheWeaponsLookFromADescriptionOrDrawing()
        {
            // The weapon's look comes from the interview, never from an in-game editor: the AI asks for a description
            // or a photo of a drawing, settles it with them, and writes it into the Hatsu.
            string prompt = HatsuLibrary.AiPrompt(new HunterProfile { name = "Gon" });
            StringAssert.Contains("draw it on paper and send you a photo", prompt);
            StringAssert.Contains("no blade editor", prompt);
            StringAssert.DoesNotContain("Draw its weapon", prompt);

            // An own-design outline that crosses itself is refused by the runtime check.
            Assert.IsTrue(WeaponSketch.CrossesItself(new List<Vector2> { new Vector2(0, 0), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 1) }));
            Assert.IsFalse(WeaponSketch.CrossesItself(new List<Vector2> { new Vector2(0, 0), new Vector2(0.9f, 0), new Vector2(0.1f, 0.05f) }));
        }

        [Test]
        public void AiReply_ImportsTheLuaBlock()
        {
            string reply = "You're an Emitter.\n\n```lua\nhatsu = { name = \"Spark\", type = \"emitter\", description = \"A shot.\", cost = 30 }\n" +
                           "function hatsu.activate(power) nen.projectile({ power = 1 }) end\n```\nSave it as spark.lua.";
            string lua = HatsuLibrary.CleanPasted(reply);
            StringAssert.StartsWith("hatsu = {", lua);
            Assert.IsTrue(HatsuRuntime.Validate(lua, out var meta, out var error), error);
            Assert.AreEqual(NenType.Emitter, meta.type);
            var hunter = new HunterProfile { custom = true, name = "Test" };
            HatsuLibrary.Adopt(hunter, lua, meta);
            Assert.AreEqual("Spark", hunter.hatsuName);
            Assert.AreEqual(NenType.Emitter, hunter.nenType);
            Assert.IsFalse(HatsuRuntime.Validate("hatsu = { type = 'Wizard' }\nfunction hatsu.activate(p) end", out _, out _), "unknown types are rejected");
            StringAssert.Contains("nen.strike", HatsuLibrary.AiPrompt(hunter), "the prompt carries the API");
        }

        [Test]
        public void HatsuSandbox_StopsLoopsAndHidesTheSystem()
        {
            Assert.IsFalse(HatsuRuntime.Validate("hatsu = {}\nfunction hatsu.activate(p) end\nwhile true do end", out _, out var loop));
            StringAssert.Contains("too long", loop);
            Assert.IsFalse(HatsuRuntime.Validate("io.open('save.json')", out _, out _), "no file access");
            Assert.IsFalse(HatsuRuntime.Validate("os.execute('calc')", out _, out _), "no shell");
            Assert.IsFalse(HatsuRuntime.Validate("load('return 1')()", out _, out _), "no loading code");
            Assert.IsFalse(HatsuRuntime.Validate("hatsu = { name = 'x' }", out _, out var missing));
            StringAssert.Contains("activate", missing);
        }

        [Test]
        public void Hatsu_CanHaveTechniquesPassivesAndMemory()
        {
            Assert.IsTrue(HatsuRuntime.Validate(HatsuLibrary.AdvancedExample, out var meta, out var error), error);
            Assert.AreEqual(NenType.Conjurer, meta.type);
            Assert.IsTrue(meta.hasActivate);
            Assert.AreEqual(2, meta.techniques.Length);
            Assert.AreEqual("Moth Lantern", meta.techniques[0].name);
            CollectionAssert.AreEquivalent(new[] { "on_hit", "on_kill" }, meta.passives);
            StringAssert.Contains("1: Moth Lantern", meta.Summary());

            // A Hatsu can be passive only, or techniques only; not empty, and not more than three techniques.
            Assert.IsTrue(HatsuRuntime.Validate("hatsu = { name = 'Echo' }\nfunction hatsu.on_hit(foe, info) end", out var passive, out error), error);
            Assert.IsFalse(passive.hasActivate);
            Assert.IsTrue(HatsuRuntime.Validate("hatsu = { techniques = { { name = 'A', activate = function(p) end } } }", out _, out error), error);
            Assert.IsFalse(HatsuRuntime.Validate("hatsu = { name = 'Nothing' }", out _, out var empty));
            StringAssert.Contains("does nothing", empty);
            string four = "hatsu = { techniques = {}, activate = function(p) end }\nfor i = 1, 4 do hatsu.techniques[i] = { activate = function(p) end } end";
            Assert.IsFalse(HatsuRuntime.Validate(four, out _, out var tooMany));
            StringAssert.Contains("at most 3", tooMany);
            Assert.IsFalse(HatsuRuntime.Validate("hatsu = { techniques = { { name = 'A' } } }", out _, out _), "a technique needs activate");
            StringAssert.Contains("nen.conjure", HatsuLibrary.AiPrompt(new HunterProfile { name = "T" }), "the prompt teaches the new API");
        }

        [Test]
        public void HatsuExamples_AllValidate()
        {
            foreach (var example in HatsuExamples.All)
            {
                Assert.IsTrue(HatsuRuntime.Validate(example.source, out var meta, out var error), $"{example.title}: {error}");
                Assert.IsTrue(meta.type.HasValue, $"{example.title} declares its type");
            }
        }

        [Test]
        public void HatsuWeapons_EveryKindBuildsFromSeveralParts()
        {
            foreach (var kind in HatsuWeapons.Kinds.Keys)
            {
                var c = HatsuConstruct.CreateCustom(null, Vector3.zero, Vector3.one, Color.cyan, 5f);
                try
                {
                    float reach = HatsuWeapons.Build(c, kind, 1f, HatsuWeapons.Tuning.Default, Color.cyan, Color.gray, Color.white);
                    Assert.Greater(reach, 0.25f, kind + " reaches");
                    var profile = HatsuWeapons.ProfileFor(kind);
                    Assert.IsNotNull(profile, kind + " has a way to be held and swung");
                    Assert.IsTrue(profile.lights.Length > 0 && profile.heavy != null, kind + " has light and heavy moves");
                    Assert.Less(profile.mainHold, reach, kind + " is held inside its own length");
                    for (int step = 0; step < 4; step++) Assert.IsNotNull(HatsuWeapons.MoveFor(profile, false, step));
                    var parts = c.GetComponentsInChildren<MeshFilter>();
                    Assert.GreaterOrEqual(parts.Length, 3, kind + " is built from parts");
                    foreach (var f in parts)
                        Assert.IsTrue(f.sharedMesh != null && f.sharedMesh.vertexCount > 0, kind + " has a real mesh");
                }
                finally { Object.DestroyImmediate(c.gameObject); }
            }
            // Any head on any hilt (claws aside) builds, reaches, and is held and swung somehow.
            foreach (var head in HatsuWeapons.Kinds.Keys)
                foreach (var hilt in HatsuWeapons.Kinds.Keys)
                {
                    string mix = head + "+" + hilt;
                    bool claws = head != hilt && (head == "claws" || hilt == "claws");
                    Assert.AreEqual(!claws, HatsuWeapons.IsKind(mix), mix);
                    if (claws) continue;
                    var c = HatsuConstruct.CreateCustom(null, Vector3.zero, Vector3.one, Color.cyan, 5f);
                    try
                    {
                        Assert.Greater(HatsuWeapons.Build(c, mix, 1f, HatsuWeapons.Tuning.Default, Color.cyan, Color.gray, Color.white), 0.15f, mix);
                        var profile = HatsuWeapons.ProfileFor(mix);
                        Assert.IsNotNull(profile, mix);
                        Assert.IsNotNull(HatsuWeapons.MoveFor(profile, true, 0), mix);
                    }
                    finally { Object.DestroyImmediate(c.gameObject); }
                }
            Assert.IsTrue(HatsuWeapons.ProfileFor("claws").fist, "claws ride the fist");

            // A weapon of the script's own design: its own blade outline and pieces, on a real hilt (twice on a twin blade).
            var design = new HatsuWeapons.Design
            {
                outline = new System.Collections.Generic.List<Vector2>
                {
                    new Vector2(0f, -0.02f), new Vector2(0.45f, -0.065f), new Vector2(0.94f, 0f), new Vector2(0.72f, 0.045f),
                    new Vector2(0.35f, 0.066f), new Vector2(0f, 0.02f),
                },
            };
            design.pieces.Add(new HatsuWeapons.Piece { shape = "cone", at = new Vector3(0f, 0.06f, 0.4f), dir = Vector3.up });
            design.pieces.Add(new HatsuWeapons.Piece { shape = "cylinder", at = new Vector3(0f, 0f, 0.9f), dir = Vector3.forward, length = 0.2f });
            design.pieces.Add(new HatsuWeapons.Piece { shape = "sphere", at = new Vector3(0.015f, 0f, 0.8f), mirror = true, paint = "edge" });
            design.pieces.Add(new HatsuWeapons.Piece { shape = "cube", at = new Vector3(0.015f, 0f, 0.6f), color = Color.black });
            design.pieces.Add(new HatsuWeapons.Piece
            {
                outline = new System.Collections.Generic.List<Vector2> { new Vector2(-0.1f, 0f), new Vector2(0.06f, 0f), new Vector2(-0.1f, -0.12f) },
                at = new Vector3(0f, -0.06f, 0.42f), depth = 0.014f,
            });
            int Built(string hilt, out float far)
            {
                var c = HatsuConstruct.CreateCustom(null, Vector3.zero, Vector3.one, Color.cyan, 5f);
                try
                {
                    far = HatsuWeapons.Build(c, hilt, 1f, HatsuWeapons.Tuning.Default, Color.cyan, Color.gray, Color.white, default, design);
                    foreach (var f in c.GetComponentsInChildren<MeshFilter>())
                        foreach (var n in f.sharedMesh.normals)
                            Assert.Greater(n.sqrMagnitude, 0.5f, $"every face of the {hilt} design is lit (no averaged-away normals)");
                    return c.GetComponentsInChildren<MeshFilter>().Length;
                }
                finally { Object.DestroyImmediate(c.gameObject); }
            }
            int swordParts = Built("sword", out float swordReach);
            Assert.AreEqual(0.13f + 1.1f, swordReach, 0.01f, "it reaches as far as its furthest piece (the rod past the snout)");
            Assert.Greater(Built("twinblade", out _), swordParts, "a twin blade carries the design at both ends");

            // Every finish builds; a bladed weapon gets glowing edges unless they're turned off.
            foreach (HatsuWeapons.Finish finish in System.Enum.GetValues(typeof(HatsuWeapons.Finish)))
                foreach (var kind in new[] { "sword", "axe", "scythe", "hammer" })
                {
                    int Parts(bool edge)
                    {
                        var c = HatsuConstruct.CreateCustom(null, Vector3.zero, Vector3.one, Color.cyan, 5f);
                        try
                        {
                            var look = new HatsuWeapons.Look { finish = finish, noEdge = !edge };
                            Assert.Greater(HatsuWeapons.Build(c, kind, 1f, HatsuWeapons.Tuning.Default, Color.cyan, Color.gray, Color.white, look), 0f);
                            foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) Assert.IsNotNull(r.sharedMaterial, $"{kind} {finish} is painted");
                            return c.GetComponentsInChildren<MeshFilter>().Length;
                        }
                        finally { Object.DestroyImmediate(c.gameObject); }
                    }
                    if (kind == "hammer") Assert.AreEqual(Parts(false), Parts(true), "a hammer has no edge");
                    else Assert.Greater(Parts(true), Parts(false), $"{kind} {finish} has a glowing edge");
                }

            var none = HatsuConstruct.CreateCustom(null, Vector3.zero, Vector3.one, Color.cyan, 5f);
            Assert.Less(HatsuWeapons.Build(none, "banana", 1f, HatsuWeapons.Tuning.Default, Color.cyan, Color.gray, Color.white), 0f);
            Object.DestroyImmediate(none.gameObject);
        }

        [Test]
        public void Hatsu_RejectsUnknownNenNames_WithAHint()
        {
            const string typo = "hatsu = { name = 'T' }\nfunction hatsu.activate(p)\n  nen.strik(nen.nearest(5), 1)\nend";
            Assert.IsFalse(HatsuRuntime.Validate(typo, out _, out var error));
            StringAssert.Contains("line 3", error);
            StringAssert.Contains("nen.strike", error, "suggests the closest real name");

            Assert.IsFalse(HatsuRuntime.Validate("hatsu = {}\nfunction hatsu.activate(p) nen.teleport(5) end", out _, out var hinted));
            StringAssert.Contains("nen.blink", hinted, "an invented name points at the function that does it");

            // Comments, strings and names the script defines itself are fine.
            const string fine = "-- nen.nothing here\n--[[ nen.nor_here ]]\nhatsu = { name = 'T', description = \"uses nen.magic\" }\n" +
                                "nen.helper = function() end\nfunction hatsu.activate(p) nen.helper(); nen.wait(0.2); nen.say('nen.x') end";
            Assert.IsTrue(HatsuRuntime.Validate(fine, out _, out var fineError), fineError);
        }

        [Test]
        public void HatsuApi_DocumentedNamesMatchTheRealTable()
        {
            var known = new List<string>(HatsuRuntime.KnownApiNames);
            known.Sort(System.StringComparer.Ordinal);
            CollectionAssert.AreEqual(known, HatsuRuntime.RegisteredApiNames());
            foreach (var name in known) StringAssert.Contains("nen." + name, HatsuLibrary.Reference, $"the reference documents nen.{name}");
        }

        [Test]
        public void HatsuSequences_PauseAndResume()
        {
            var script = new MoonSharp.Interpreter.Script(MoonSharp.Interpreter.CoreModules.Preset_SoftSandbox);
            script.Globals["wait"] = MoonSharp.Interpreter.DynValue.NewCallback((c, a) =>
                MoonSharp.Interpreter.DynValue.NewYieldReq(new MoonSharp.Interpreter.DynValue[0]));
            script.DoString("steps = 0\nfunction seq() steps = 1; wait(); steps = 2; wait(); steps = 3 end\n" +
                            "function guarded() local ok = pcall(function() wait() end); steps = ok and 10 or -10 end\n" +
                            "function forever() while true do end end");

            var co = HatsuRuntime.GuardedCoroutine(script, script.Globals.Get("seq"));
            Assert.AreEqual(HatsuRuntime.RunState.Waiting, HatsuRuntime.Resume(co, null, out _));
            Assert.AreEqual(1, script.Globals.Get("steps").Number);
            Assert.AreEqual(HatsuRuntime.RunState.Waiting, HatsuRuntime.Resume(co, null, out _));
            Assert.AreEqual(HatsuRuntime.RunState.Done, HatsuRuntime.Resume(co, null, out var error), error);
            Assert.AreEqual(3, script.Globals.Get("steps").Number);

            Assert.AreEqual(HatsuRuntime.RunState.Failed,
                HatsuRuntime.Resume(HatsuRuntime.GuardedCoroutine(script, script.Globals.Get("forever")), null, out var loopError));
            StringAssert.Contains("too long", loopError);

            // A wait inside pcall: whatever MoonSharp does with it, it must not hang or count as a pause that never ends.
            var p = HatsuRuntime.GuardedCoroutine(script, script.Globals.Get("guarded"));
            var state = HatsuRuntime.Resume(p, null, out var pcallError);
            if (state == HatsuRuntime.RunState.Waiting) state = HatsuRuntime.Resume(p, null, out pcallError);
            Debug.Log($"wait inside pcall: {state}, steps = {script.Globals.Get("steps").Number}, error = {pcallError}");
            Assert.AreNotEqual(HatsuRuntime.RunState.Waiting, state);
        }

        [Test]
        public void Hatsu_GrowsWithMastery()
        {
            Assert.AreEqual(1f, HatsuRuntime.MasteryFactor(0f), 1e-4);
            Assert.AreEqual(1.25f, HatsuRuntime.MasteryFactor(50f), 1e-4);
            Assert.AreEqual(1.5f, HatsuRuntime.MasteryFactor(250f), 1e-4, "capped at mastery 100");
        }

        [Test]
        public void HatsuErrors_QuoteTheLine()
        {
            string source = "hatsu = { name = 'x' }\nfunction hatsu.activate(p)\n  nen.strike(foe, 1 +)\nend";
            Assert.IsFalse(HatsuRuntime.Validate(source, out _, out var error));
            StringAssert.Contains("nen.strike(foe, 1 +)", HatsuPage.WithLine(error, source), "the error quotes the broken line");
        }

        [Test]
        public void SaveSlots_KeepTheOldSaveInSlotOne()
        {
            Assert.AreEqual("hunter_awakening_save.json", SaveService.FileFor(1), "saves from before slots stay in slot 1");
            Assert.AreEqual("hunter_awakening_save_2.json", SaveService.FileFor(2));
            Assert.AreNotEqual(SaveService.FileFor(2), SaveService.FileFor(3));
        }

        [Test]
        public void Aura_IsADailyBudget()
        {
            float pool = StatEffects.AuraCapacity(10);
            float renPerSecond = StatEffects.RenOutput(10) * StatEffects.AuraDrainScale;
            Assert.Greater(pool / renPerSecond, 150f, "a full pool holds Ren through a long fight");
            Assert.Less(StatEffects.JajankenChantCost(10), pool * 0.15f, "several Rocks fit in one pool");
            Assert.Greater(StatEffects.KoAuraCost(0f), renPerSecond * 10f, "a Ko costs far more than holding Ren for a while");
            Assert.Less(StatEffects.RestRefillSeconds(40), StatEffects.RestRefillSeconds(10), "Recovery Rate speeds up resting");
            Assert.Less(StatEffects.ZetsuAuraRecovery(10) * 60f, pool * 0.5f, "Zetsu recovery is slow: a minute gives back less than half");
        }

        [Test]
        public void HunterXp_LevelsUpAndBoostsStats()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            Assert.AreEqual(1, p.HunterLevel);
            Assert.AreEqual(0, p.AddHunterXp(StatEffects.XpToNextLevel(1) - 1), "one short of the next level");
            Assert.AreEqual(1, p.AddHunterXp(1), "the last point levels up");
            Assert.AreEqual(2, p.HunterLevel);
            Assert.Greater(StatEffects.XpToNextLevel(5), StatEffects.XpToNextLevel(1), "later levels take more XP");
            Assert.AreEqual(1f, StatEffects.HunterLevelDamageFactor(1), 1e-4f, "no bonus at level 1");
            Assert.Greater(StatEffects.HunterLevelHealthFactor(10), 1f);
            var (into, needed) = StatEffects.LevelProgress(StatEffects.XpToNextLevel(1) + 5);
            Assert.AreEqual(5, into, 1e-6);
            Assert.AreEqual(StatEffects.XpToNextLevel(2), needed, 1e-6);
        }

        [Test]
        public void IncompleteSession_GivesNoAdaptation_ButStillCostsFatigue()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            var o = Good();
            o.completion = 0.1f;
            var report = p.ApplyExercise(definition, o);
            Assert.AreEqual(10.0, p.GetAttribute(AttributeId.Strength), 1e-9);
            Assert.IsFalse(report.adapted);
            Assert.Greater(p.Fatigue.Immediate, 0f);
        }

        [Test]
        public void Fatigue_ReducesGains()
        {
            var fresh = new ProgressionService(config, PlayerState.CreateNew());
            fresh.ApplyExercise(definition, Good());
            double freshGain = fresh.GetAttribute(AttributeId.Strength) - 10.0;

            var tired = new ProgressionService(config, PlayerState.CreateNew());
            var o = Good();
            o.readiness = 0.3f;
            tired.ApplyExercise(definition, o);
            double tiredGain = tired.GetAttribute(AttributeId.Strength) - 10.0;

            Assert.Less(tiredGain, freshGain);
        }

        [Test]
        public void RepeatedSloppySessions_HaveDiminishingReturns()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            var sloppy = new ExerciseOutcome { completion = 1f, quality = 0.2f, intensity = 1f, readiness = 1f };
            p.ApplyExercise(definition, sloppy);
            double first = p.GetAttribute(AttributeId.Strength) - 10.0;
            p.State.fatigue.immediate = 0f;
            p.State.fatigue.accumulated = 0f;
            double before = p.GetAttribute(AttributeId.Strength);
            p.ApplyExercise(definition, sloppy);
            double second = p.GetAttribute(AttributeId.Strength) - before;
            Assert.Less(second, first);
        }

        [Test]
        public void Breakthroughs_UnlockOnce_AndSurviveSaveRoundTrip()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            Assert.IsFalse(p.HasBreakthrough(Breakthroughs.IronBody));
            Assert.IsTrue(p.UnlockBreakthrough(Breakthroughs.IronBody));
            Assert.IsFalse(p.UnlockBreakthrough(Breakthroughs.IronBody), "second unlock is a no-op");
            Assert.IsFalse(p.UnlockBreakthrough("not_a_breakthrough"));

            var loaded = JsonUtility.FromJson<PlayerState>(JsonUtility.ToJson(p.State));
            loaded.Sanitize();
            Assert.IsTrue(new ProgressionService(config, loaded).HasBreakthrough(Breakthroughs.IronBody));
        }

        [Test]
        public void Strain_FromOverload_ReducesGainsAndHealsWithRest()
        {
            definition.stressedArea = BodyArea.Upper;
            var p = new ProgressionService(config, PlayerState.CreateNew());
            var failed = Good();
            failed.strain = 70f;
            var report = p.ApplyExercise(definition, failed);
            Assert.AreEqual(70f, p.GetStrain(BodyArea.Upper), 1e-3f);
            Assert.AreEqual(0f, p.GetStrain(BodyArea.Lower));
            Assert.Greater(report.strainAdded, 0f);
            Assert.Less(p.StrainPenalty(BodyArea.Upper), 1f);

            // A strained area trains less effectively.
            var fresh = new ProgressionService(config, PlayerState.CreateNew());
            fresh.ApplyExercise(definition, Good());
            double freshGain = fresh.GetAttribute(AttributeId.Strength) - 10.0;
            p.State.fatigue.immediate = p.State.fatigue.accumulated = 0f;
            double before = p.GetAttribute(AttributeId.Strength);
            p.ApplyExercise(definition, Good());
            Assert.Less(p.GetAttribute(AttributeId.Strength) - before, freshGain);

            p.TickActiveTime(10f, true);
            Assert.Less(p.GetStrain(BodyArea.Upper), 70f, "rest heals strain");
        }

        [Test]
        public void SparringRecords_ArePerTier_AndKeepPreTierSaves()
        {
            var state = PlayerState.CreateNew();
            state.Record("sparring_rival").bestMetric = 50f; // a pre-tier save's best win
            var p = new ProgressionService(config, state);
            Assert.AreEqual(50f, p.BestSparringTime("rival"));
            p.RecordCombat("veteran", true, 80f, "win");
            p.RecordCombat("veteran", true, 90f, "slower win");
            Assert.AreEqual(80f, p.BestSparringTime("veteran"));
            Assert.AreEqual(0f, p.BestSparringTime("elite"));
            Assert.AreEqual(50f, p.BestSparringTime("rival"));
        }

        [Test]
        public void RecoveryTraining_TrainsRecoveryRateAndEfficiency()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            p.AwakenAura(100f);
            double recovery = p.GetAttribute(AttributeId.RecoveryRate);
            Assert.IsFalse(RecoveryTraining.CompleteRest(p, 10f, 30f), "resting while fresh trains nothing");
            Assert.IsTrue(RecoveryTraining.CompleteRest(p, 70f, 30f));
            Assert.Greater(p.GetAttribute(AttributeId.RecoveryRate), recovery);

            double efficiency = p.GetAttribute(AttributeId.Efficiency);
            Assert.IsFalse(RecoveryTraining.CompleteZetsu(p, 5f), "a short Zetsu isn't breathing practice");
            Assert.IsTrue(RecoveryTraining.CompleteZetsu(p, 40f));
            Assert.Greater(p.GetAttribute(AttributeId.Efficiency), efficiency);
            Assert.AreEqual(0f, p.Fatigue.Immediate, 0.001f, "recovering costs no fatigue");
        }

        [Test]
        public void Quests_OpenAsThingsHappen()
        {
            var p = new ProgressionService(config, PlayerState.CreateNew());
            var hunter = Quests.Find("hunter").Value;
            var nen = Quests.Find("nen").Value;
            Assert.IsTrue(Quests.Find("start").Value.trigger(p), "the opening quest is there from the start");
            Assert.IsTrue(Quests.Find("start").Value.main);
            Assert.IsFalse(hunter.main, "the Hunter Exam is a side goal");
            Assert.IsFalse(hunter.trigger(p), "…that only comes up once you've proven yourself at the post");
            Assert.IsFalse(nen.trigger(p), "Nen is unknown until you see it");
            Assert.IsFalse(Quests.KitePresent(p), "Kite isn't around yet");
            Assert.IsFalse(Quests.AntsAwake(p), "the woods are quiet");
            p.MarkStory(Quests.SawNen);
            Assert.IsTrue(nen.trigger(p));
            Assert.IsTrue(Quests.KitePresent(p));
            p.MarkStory(Quests.Licensed);
            Assert.IsTrue(Quests.Find("ants").Value.trigger(p), "a licensed Hunter hears the rumour");
            Assert.IsFalse(Quests.AntsAwake(p), "…but the ants only appear once Kite has told you");
        }

        [Test]
        public void Quests_OldSaveMovesToTheNewLog()
        {
            // An old save part-way up the exam bar: three sessions in, Rookie and Scrapper beaten.
            var state = PlayerState.CreateNew();
            var p = new ProgressionService(config, state);
            for (int i = 0; i < 3; i++) p.ApplyExercise(definition, Good());
            state.Record(ProgressionService.SparringRecordId("rookie")).bestMetric = 30f;
            state.Record(ProgressionService.SparringRecordId("scrapper")).bestMetric = 30f;
            state.quests.Add(new QuestEntry { id = "hunter", step = 3 });
            Quests.Migrate(p);
            Assert.AreEqual(0, Quests.Entry(p, "hunter").step, "on the exam's entry bar");
            Assert.IsTrue(Quests.IsDone(p, "start"), "the opening is behind them");
            Quests.Migrate(p);
            Assert.AreEqual(1, state.quests.FindAll(e => e.id == "start").Count, "runs once");

            // An old save still in the opening: the exam quest waits until it comes up.
            var fresh = PlayerState.CreateNew();
            var q = new ProgressionService(config, fresh);
            fresh.quests.Add(new QuestEntry { id = "hunter", step = 1 });
            Quests.Migrate(q);
            Assert.IsNull(Quests.Entry(q, "hunter"));
            Assert.AreEqual(0, Quests.Entry(q, "start").step);

            // Part-way up the old ladder (at the Veteran): the two new fighters are skipped, not sent back down.
            var climber = PlayerState.CreateNew();
            var c = new ProgressionService(config, climber);
            climber.quests.Add(new QuestEntry { id = "street", step = 5 });
            Quests.Migrate(c);
            Assert.AreEqual(7, Quests.Entry(c, "street").step);
            StringAssert.Contains("Veteran", Quests.Find("street").Value.steps[7].text(c));
            Quests.Migrate(c);
            Assert.AreEqual(7, Quests.Entry(c, "street").step, "runs once");

            // A licensed Hunter keeps the finished quest.
            var done = PlayerState.CreateNew();
            var r = new ProgressionService(config, done);
            r.MarkStory(Quests.Licensed);
            done.quests.Add(new QuestEntry { id = "hunter", step = 5, done = true });
            Quests.Migrate(r);
            Assert.IsTrue(Quests.IsDone(r, "hunter"));
        }

        [Test]
        public void License_IsNeverNeededForNenOrTheAnts()
        {
            // The required story path, walked without ever taking the Hunter Exam.
            var p = new ProgressionService(config, PlayerState.CreateNew());

            // The Veteran Hunter at the arena post is strong enough in Nen to be noticed (QuestTracker.WatchForNen).
            var veteran = System.Array.Find(RivalTier.Defaults(), t => t.id == "veteran");
            Assert.GreaterOrEqual(veteran.presence, QuestTracker.NenPresence, "fighting the Veteran starts the Nen story");

            p.MarkStory(Quests.SawNen); // what fighting the Veteran marks
            Assert.IsTrue(Quests.Find("nen").Value.trigger(p), "the Nen quest starts");
            Assert.IsTrue(Quests.KitePresent(p), "Kite appears");
            Assert.IsTrue(Mentor.BeatReady("nen_intro", p), "Kite explains Nen");

            p.MarkStory(Quests.KiteTaught);
            p.AwakenAura(100f);
            Assert.IsTrue(Quests.Find("type").Value.trigger(p), "Water Divination follows");

            var ants = Quests.Find("ants").Value;
            Assert.IsFalse(ants.trigger(p), "the rumour waits for the Veteran to be beaten");
            p.State.Record(ProgressionService.SparringRecordId("veteran")).bestMetric = 60f;
            Assert.IsTrue(ants.trigger(p), "an awakened fighter who beat the Veteran hears the rumour");

            p.State.quests.Add(new QuestEntry { id = "ants" });
            Assert.IsTrue(Mentor.BeatReady("hunt", p), "Kite sends you to the woods");
            p.MarkStory(Quests.AntsArc); // what Kite's "hunt" beat marks
            Assert.IsTrue(Quests.AntsAwake(p), "the ant camps appear");

            Assert.IsFalse(p.HasHeardStory(Quests.Licensed), "all of it without a License");
        }

        [Test]
        public void Arena_NewFightersJoinTheLadderInTheirPlace()
        {
            // A scene built before the Boxer and the Champion: its own (tuned) values stay, the new ones slot in.
            var old = System.Array.FindAll(RivalTier.Defaults(), t => t.id != "boxer" && t.id != "champion");
            old[0].maxHealth = 123f;
            var custom = new RivalTier { id = "custom" };
            var scene = new System.Collections.Generic.List<RivalTier>(old) { custom }.ToArray();
            var ladder = RivalTier.WithNewDefaults(scene);
            var ids = System.Array.ConvertAll(ladder, t => t.id);
            Assert.AreEqual(new[] { "rookie", "brawler", "scrapper", "thrower", "boxer", "rival", "champion", "veteran", "elite", "custom" }, ids);
            Assert.AreEqual(123f, ladder[0].maxHealth, "the scene's values are kept");
            // The ladder climbs: every fighter before the Veteran is below the presence that reads as Nen.
            foreach (var t in ladder)
                if (System.Array.IndexOf(ids, t.id) < System.Array.IndexOf(ids, "veteran")) Assert.Less(t.presence, 20f, t.id);
        }

        [Test]
        public void Quests_ExamBarIsReachableByTraining()
        {
            // Good sessions on one attribute: the exam's entry bar should take real work, but not forever.
            var p = new ProgressionService(config, PlayerState.CreateNew());
            int sessions = 0;
            while (p.GetAttribute(AttributeId.Strength) < Quests.ExamStrength && sessions < 200)
            {
                p.ApplyExercise(definition, Good());
                p.Fatigue.Recover(1000f, true);
                sessions++;
            }
            UnityEngine.Debug.Log($"Strength {Quests.ExamStrength} after {sessions} good sessions");
            Assert.Less(sessions, 40, "reachable");
            Assert.GreaterOrEqual(sessions, 5, "not trivial: several perfect sessions per attribute, more in real play");
        }

        [Test]
        public void RequiresAura_BlocksAdaptationUntilAwakened()
        {
            definition.requiresAura = true;
            var p = new ProgressionService(config, PlayerState.CreateNew());
            Assert.IsFalse(p.ApplyExercise(definition, Good()).adapted);
            p.AwakenAura(100f);
            Assert.IsTrue(p.ApplyExercise(definition, Good()).adapted);
        }
    }

    public class PlayerStateTests
    {
        [Test]
        public void Sanitize_RepairsInvalidValues()
        {
            var s = PlayerState.CreateNew();
            s.Attribute(AttributeId.Speed).value = double.NaN;
            s.Mastery(TechniqueId.Dodge).value = float.PositiveInfinity;
            s.fatigue.immediate = 900f;
            s.aura.current = 50f; // not awakened
            s.history = null;
            s.Sanitize();
            Assert.AreEqual(PlayerState.Baseline, s.Attribute(AttributeId.Speed).value);
            Assert.AreEqual(0f, s.Mastery(TechniqueId.Dodge).value);
            Assert.AreEqual(100f, s.fatigue.immediate);
            Assert.AreEqual(0f, s.aura.current);
            Assert.IsNotNull(s.history);
        }

        [Test]
        public void JsonRoundTrip_PreservesProgress()
        {
            var s = PlayerState.CreateNew();
            s.Attribute(AttributeId.Strength).value = 23.456789;
            s.Mastery(TechniqueId.Ten).value = 31f;
            s.aura.awakened = true;
            s.aura.current = 42f;
            s.trainingSessions = 7;

            var loaded = JsonUtility.FromJson<PlayerState>(JsonUtility.ToJson(s));
            SaveService.Migrate(loaded);
            loaded.Sanitize();

            Assert.AreEqual(23.456789, loaded.Attribute(AttributeId.Strength).value, 1e-9);
            Assert.AreEqual(31f, loaded.Mastery(TechniqueId.Ten).value);
            Assert.IsTrue(loaded.aura.awakened);
            Assert.AreEqual(42f, loaded.aura.current);
            Assert.AreEqual(7, loaded.trainingSessions);
            Assert.AreEqual(PlayerState.CurrentSchemaVersion, loaded.schemaVersion);
        }
    }
}
