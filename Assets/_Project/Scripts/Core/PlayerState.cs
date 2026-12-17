using System;
using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    [Serializable] public class AttributeEntry { public AttributeId id; public double value; }
    [Serializable] public class MasteryEntry { public TechniqueId id; public float value; }
    [Serializable] public class FatigueState { public float immediate; public float accumulated; }
    [Serializable] public class AuraState { public bool awakened; public float current; }
    /// <summary>Strain per body area, 0..100 (GDD §9.3). Comes from overload, not chance.</summary>
    [Serializable] public class InjuryState { public float upper; public float lower; }

    [Serializable]
    public class ExerciseRecord
    {
        public string exerciseId;
        public int sessions;
        public float bestQuality;
        public float bestMetric;
        public int lowQualityStreak;
    }

    [Serializable]
    public class HistoryEntry
    {
        public string title;
        public string summary;
        public double activeTime;
    }

    public enum NenType { Enhancer, Transmuter, Emitter, Conjurer, Manipulator, Specialist }

    /// <summary>
    /// Who the player is: Gon, or a Hunter they created (name, body, height, aura colour), their Nen type and their
    /// Hatsu — a Lua script (run sandboxed by HatsuRuntime) plus its name, description and vow. Saved with progress.
    /// </summary>
    [Serializable]
    public class HunterProfile
    {
        public bool custom;
        public string name = "Gon";
        public string body = "Gon";
        public float height = 1f;
        public Color auraColor = new Color(1f, 0.55f, 0.15f);
        /// <summary>How the aura moves: 0 calm and steady .. 1 wild and leaping (0.5 = as anyone's).</summary>
        public float auraTemper = 0.5f;
        /// <summary>How big it burns compared with anyone else's of the same strength (0.8 .. 1.25).</summary>
        public float auraSize = 1f;
        public NenType nenType = NenType.Enhancer;
        public string hatsuName = "Jajanken";
        public string hatsuDescription = "";
        public string hatsuVow = "";
        /// <summary>The Hatsu's Lua source (empty for Gon, who uses Jajanken).</summary>
        public string hatsuSource = "";
        /// <summary>The source the interview generated, so edits can be undone.</summary>
        public string generatedSource = "";
        public List<string> interviewAnswers = new List<string>();
        /// <summary>The aura colour follows the Nen type once it's revealed (chosen at creation).</summary>
        public bool auraFromType = true;

        /// <summary>
        /// Colours for the body's customization slots (materials named Skin, Hair, Top, Bottom, Shoes on the game's own
        /// bodies). A clear colour (alpha 0, the default and what older saves load as) keeps the model's own colour.
        /// </summary>
        public Color skinColor, hairColor, topColor, bottomColor, shoesColor;

        public static readonly string[] ColorSlots = { "Skin", "Hair", "Top", "Bottom", "Shoes" };

        public Color GetSlotColor(string slot) => slot switch
        {
            "Skin" => skinColor, "Hair" => hairColor, "Top" => topColor, "Bottom" => bottomColor, "Shoes" => shoesColor, _ => Color.clear,
        };

        public void SetSlotColor(string slot, Color c)
        {
            switch (slot)
            {
                case "Skin": skinColor = c; break;
                case "Hair": hairColor = c; break;
                case "Top": topColor = c; break;
                case "Bottom": bottomColor = c; break;
                case "Shoes": shoesColor = c; break;
            }
        }

        /// <summary>
        /// A created Hunter's Nen type and Hatsu are only defined at their first Water Divination (Kite's interview runs
        /// there); until then they're unknown. Gon's are fixed from the start, only revealed by the glass.
        /// </summary>
        public bool NenRevealed => !custom || !string.IsNullOrEmpty(hatsuSource);
        /// <summary>What the Hatsu remembers between sessions (nen.store / nen.recall): parallel keys and values.</summary>
        public List<string> memoryKeys = new List<string>();
        public List<string> memoryValues = new List<string>();
    }

    [Serializable]
    public class QuestEntry
    {
        public string id;
        public int step;
        public bool done;
    }

    /// <summary>
    /// Canonical, serializable player progress. Only <see cref="ProgressionService"/> should write to it.
    /// </summary>
    [Serializable]
    public class PlayerState
    {
        public const int CurrentSchemaVersion = 1;
        public const int MaxHistory = 40;
        public const double Baseline = 10;

        public int schemaVersion = CurrentSchemaVersion;
        public List<AttributeEntry> attributes = new List<AttributeEntry>();
        public List<MasteryEntry> mastery = new List<MasteryEntry>();
        public FatigueState fatigue = new FatigueState();
        public AuraState aura = new AuraState();
        public InjuryState injury = new InjuryState();
        public List<ExerciseRecord> records = new List<ExerciseRecord>();
        public List<HistoryEntry> history = new List<HistoryEntry>();
        public List<string> knowledge = new List<string>();
        /// <summary>Field encounters (ant squads, the King) beaten for good.</summary>
        public List<string> clearedEncounters = new List<string>();
        /// <summary>Gon by default; a created Hunter otherwise.</summary>
        public HunterProfile hunter = new HunterProfile();
        /// <summary>Hunter experience from beating opponents (Hunter Level is derived from it).</summary>
        public double hunterXp;
        /// <summary>Times the King has been beaten (each rematch brings him back stronger).</summary>
        public int kingDefeats;
        /// <summary>Times the Hunter Exam was attempted (failing is fine: apply again whenever you like).</summary>
        public int examAttempts;
        /// <summary>After a failed exam: the training-session count the candidate must reach before applying again.</summary>
        public int examRetryAfterSessions;
        /// <summary>Fish caught off the pier and deliveries run from the odd-jobs board (early side activities).</summary>
        public int fishCaught, deliveriesDone;
        /// <summary>Money (Jenny): quest rewards now; travel, the Hunter Portal and items later.</summary>
        public long jenny;
        /// <summary>The bag: items and how many of each (see <see cref="Inventory"/>). Missing in old saves = empty.</summary>
        public List<ItemStack> inventory = new List<ItemStack>();
        /// <summary>Quests that have started: their current step and whether they're done (see Quests).</summary>
        public List<QuestEntry> quests = new List<QuestEntry>();
        /// <summary>The quest the player chose to follow (HUD panel and compass); empty = the game picks.</summary>
        public string trackedQuest = "";
        public int trainingSessions;
        public double activePlaySeconds;
        /// <summary>The area (scene) the saved position belongs to — see <see cref="Areas"/>. Empty in old saves.</summary>
        public string area = "";
        public bool hasPosition;
        public Vector3 position;
        public float yaw;
        public string lastSavedUtc;

        public static PlayerState CreateNew()
        {
            var s = new PlayerState();
            s.Sanitize();
            return s;
        }

        public AttributeEntry Attribute(AttributeId id)
        {
            foreach (var a in attributes)
                if (a.id == id) return a;
            var entry = new AttributeEntry { id = id, value = Baseline };
            attributes.Add(entry);
            return entry;
        }

        public MasteryEntry Mastery(TechniqueId id)
        {
            foreach (var m in mastery)
                if (m.id == id) return m;
            var entry = new MasteryEntry { id = id };
            mastery.Add(entry);
            return entry;
        }

        public ExerciseRecord Record(string exerciseId)
        {
            foreach (var r in records)
                if (r.exerciseId == exerciseId) return r;
            var entry = new ExerciseRecord { exerciseId = exerciseId };
            records.Add(entry);
            return entry;
        }

        /// <summary>Repairs missing or invalid data after loading (GDD §12.3 validation).</summary>
        public void Sanitize()
        {
            attributes ??= new List<AttributeEntry>();
            mastery ??= new List<MasteryEntry>();
            fatigue ??= new FatigueState();
            aura ??= new AuraState();
            injury ??= new InjuryState();
            records ??= new List<ExerciseRecord>();
            history ??= new List<HistoryEntry>();
            knowledge ??= new List<string>();
            quests ??= new List<QuestEntry>();
            clearedEncounters ??= new List<string>();
            Inventory.Sanitize(this);
            hunter ??= new HunterProfile();
            hunter.interviewAnswers ??= new List<string>();
            if (string.IsNullOrWhiteSpace(hunter.name)) hunter.name = "Gon";
            hunter.height = Mathf.Clamp(hunter.height <= 0f ? 1f : hunter.height, 0.85f, 1.2f);

            attributes.RemoveAll(a => a == null || !Enum.IsDefined(typeof(AttributeId), a.id));
            mastery.RemoveAll(m => m == null || !Enum.IsDefined(typeof(TechniqueId), m.id));
            records.RemoveAll(r => r == null || string.IsNullOrEmpty(r.exerciseId));
            history.RemoveAll(h => h == null);

            foreach (AttributeId id in Enum.GetValues(typeof(AttributeId)))
            {
                var a = Attribute(id);
                if (double.IsNaN(a.value) || double.IsInfinity(a.value) || a.value < 1) a.value = Baseline;
            }
            foreach (TechniqueId id in Enum.GetValues(typeof(TechniqueId)))
            {
                var m = Mastery(id);
                if (float.IsNaN(m.value) || float.IsInfinity(m.value)) m.value = 0;
                m.value = Mathf.Clamp(m.value, 0f, 10000f);
            }

            fatigue.immediate = SafeClamp(fatigue.immediate, 0, 100);
            fatigue.accumulated = SafeClamp(fatigue.accumulated, 0, 100);
            aura.current = SafeClamp(aura.current, 0, float.MaxValue);
            injury.upper = SafeClamp(injury.upper, 0, 100);
            injury.lower = SafeClamp(injury.lower, 0, 100);
            if (!aura.awakened) aura.current = 0;
            if (trainingSessions < 0) trainingSessions = 0;
            if (double.IsNaN(activePlaySeconds) || activePlaySeconds < 0) activePlaySeconds = 0;
            if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z)) hasPosition = false;
            while (history.Count > MaxHistory) history.RemoveAt(0);
            if (hunter != null)
            {
                hunter.hatsuSource = HatsuLibrary.Newlines(hunter.hatsuSource);
                hunter.generatedSource = HatsuLibrary.Newlines(hunter.generatedSource);
            }
        }

        static float SafeClamp(float v, float min, float max) => float.IsNaN(v) ? min : Mathf.Clamp(v, min, max);
    }
}
