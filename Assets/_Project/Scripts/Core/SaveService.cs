using System;
using System.IO;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Versioned local JSON save. Loading never simulates elapsed real time (no offline progress).</summary>
    public class SaveService
    {
        public const int Slots = 3;
        const string SlotPref = "HunterAwakening.SaveSlot";

        /// <summary>The save slot in play (1–3), remembered between launches.</summary>
        public static int ActiveSlot
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(SlotPref, 1), 1, Slots);
            set
            {
                PlayerPrefs.SetInt(SlotPref, Mathf.Clamp(value, 1, Slots));
                PlayerPrefs.Save();
            }
        }

        /// <summary>Slot 1 keeps the original file name, so saves from before slots existed stay in slot 1.</summary>
        public static string FileFor(int slot) => slot <= 1 ? "hunter_awakening_save.json" : $"hunter_awakening_save_{slot}.json";

        public static SaveService ForSlot(int slot) => new SaveService(FileFor(slot));

        /// <summary>A Hunter has been started in this save (chosen or created, trained or awakened).</summary>
        public static bool Started(PlayerState s) =>
            s != null && (s.trainingSessions > 0 || (s.aura != null && s.aura.awakened)
                          || (s.knowledge != null && s.knowledge.Contains("story:chosen")));

        /// <summary>A short look at a slot for the title screen (null when it's empty or unreadable).</summary>
        public static PlayerState Peek(int slot)
        {
            var s = ForSlot(slot);
            if (!s.Exists) return null;
            try { return JsonUtility.FromJson<PlayerState>(File.ReadAllText(s.FilePath)); }
            catch { return null; }
        }

        public SaveService(string fileName = "hunter_awakening_save.json")
        {
            FilePath = Path.Combine(Application.persistentDataPath, fileName);
        }

        public string FilePath { get; }
        public bool Exists => File.Exists(FilePath);

        public bool TryLoad(out PlayerState state, out string error)
        {
            state = null;
            error = null;
            if (!Exists) return false;
            try
            {
                state = JsonUtility.FromJson<PlayerState>(File.ReadAllText(FilePath));
                if (state == null) throw new InvalidDataException("empty save file");
                Migrate(state);
                state.Sanitize();
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                state = null;
                try { File.Copy(FilePath, FilePath + ".corrupt", true); } catch { /* best effort backup */ }
                Debug.LogWarning($"[SaveService] Failed to load {FilePath}: {e}");
                return false;
            }
        }

        public void Save(PlayerState state)
        {
            state.schemaVersion = PlayerState.CurrentSchemaVersion;
            state.lastSavedUtc = DateTime.UtcNow.ToString("o");
            string json = JsonUtility.ToJson(state, true);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Copy(temp, FilePath, true);
            File.Delete(temp);
        }

        public void Delete()
        {
            if (Exists) File.Delete(FilePath);
        }

        public static void Migrate(PlayerState state)
        {
            if (state.schemaVersion <= 0) state.schemaVersion = 1; // pre-versioned saves share the v1 layout
            if (state.schemaVersion > PlayerState.CurrentSchemaVersion)
                Debug.LogWarning($"[SaveService] Save schema v{state.schemaVersion} is newer than supported v{PlayerState.CurrentSchemaVersion}; loading what is recognised.");
            // Future: if (state.schemaVersion < 2) { ...upgrade v1 -> v2...; state.schemaVersion = 2; }
        }
    }
}
