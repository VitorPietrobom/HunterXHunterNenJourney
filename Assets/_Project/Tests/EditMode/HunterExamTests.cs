using NUnit.Framework;

namespace HunterAwakening.Tests
{
    public class HunterExamTests
    {
        [Test]
        public void Marathon_IsBeatableAtTheEntryBar_ButNotAtAFreshPace()
        {
            const float route = 300f; // about the length of the exam site's tunnel course
            float limit = HunterExam.MarathonLimit(route);
            Assert.Less(route / StatEffects.RunSpeed(Quests.ExamSpeed), limit, "a candidate at the bar should finish in time");
            Assert.Greater(route / StatEffects.RunSpeed(PlayerState.Baseline), limit, "an untrained runner should not");
        }

        [Test]
        public void EntryBar_NeedsAllThreeAttributesAndAStreetWin()
        {
            var state = PlayerState.CreateNew();
            var config = UnityEngine.ScriptableObject.CreateInstance<ProgressionConfig>();
            var p = new ProgressionService(config, state);
            Assert.IsFalse(Quests.ReadyForExam(p));
            state.Attribute(AttributeId.Strength).value = Quests.ExamStrength;
            state.Attribute(AttributeId.Speed).value = Quests.ExamSpeed;
            Assert.IsFalse(Quests.ReadyForExam(p), "Endurance is still below the bar");
            state.Attribute(AttributeId.Endurance).value = Quests.ExamEndurance;
            Assert.IsFalse(Quests.ReadyForExam(p), "the booth also wants a win over the Street Scrapper");
            state.Record(ProgressionService.SparringRecordId(Quests.ExamFightTier)).bestMetric = 30f;
            Assert.IsTrue(Quests.ReadyForExam(p));
            UnityEngine.Object.DestroyImmediate(config);
        }
    }
}
