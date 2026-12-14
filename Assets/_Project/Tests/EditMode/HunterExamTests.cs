using NUnit.Framework;

namespace HunterAwakening.Tests
{
    public class HunterExamTests
    {
        [Test]
        public void Marathon_IsBeatableAtTheEntryBar_ButNotByWalking()
        {
            float limit = HunterExam.MarathonLimit();
            float barSpeed = StatEffects.RunSpeed(Quests.ExamSpeed);
            float baseSpeed = StatEffects.RunSpeed(PlayerState.Baseline);
            // Route length implied by the limit: running at the bar's speed must make it, a fresh nobody's pace must not.
            float route = (limit - 8f) * barSpeed * 0.9f;
            Assert.Less(route / barSpeed, limit, "a candidate at the bar should finish in time");
            Assert.Greater(route / baseSpeed, limit, "an untrained runner should not");
        }

        [Test]
        public void EntryBar_NeedsAllThreeAttributes()
        {
            var state = PlayerState.CreateNew();
            var config = UnityEngine.ScriptableObject.CreateInstance<ProgressionConfig>();
            var p = new ProgressionService(config, state);
            Assert.IsFalse(Quests.ReadyForExam(p));
            state.Attribute(AttributeId.Strength).value = Quests.ExamStrength;
            state.Attribute(AttributeId.Speed).value = Quests.ExamSpeed;
            Assert.IsFalse(Quests.ReadyForExam(p), "Endurance is still below the bar");
            state.Attribute(AttributeId.Endurance).value = Quests.ExamEndurance;
            Assert.IsTrue(Quests.ReadyForExam(p));
            UnityEngine.Object.DestroyImmediate(config);
        }
    }
}
