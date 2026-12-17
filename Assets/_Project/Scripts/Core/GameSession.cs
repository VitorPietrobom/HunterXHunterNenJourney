using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HunterAwakening
{
    /// <summary>Scene-level composition root: owns the progression and save services and global UI state.</summary>
    [DefaultExecutionOrder(-100)]
    public class GameSession : MonoBehaviour
    {
        public class Notice
        {
            public string text;
            public float expires;
        }

        public static GameSession Instance { get; private set; }

        [SerializeField] ProgressionConfig config;
        [SerializeField] PlayerContext player;
        [SerializeField] bool loadSaveOnStart = true;
        [SerializeField] float autosaveInterval = 60f;

        readonly List<Notice> notices = new List<Notice>();
        float autosaveTimer;
        bool leavingScene;

        public ProgressionService Progression { get; private set; }
        public SaveService Saves { get; private set; }
        public PlayerContext Player => player;
        bool dashboardOpen;
        /// <summary>The journal (Tab) is open; opening and closing it make a sound.</summary>
        public bool DashboardOpen
        {
            get => dashboardOpen;
            set
            {
                if (value == dashboardOpen) return;
                dashboardOpen = value;
                if (value) ImpactEffects.UiOpen(); else ImpactEffects.UiClose();
            }
        }
        /// <summary>The dashboard shows the Hunter's Guide instead of progression (the notice board opens it there).</summary>
        public bool GuidePage
        {
            get => Page == DashboardPage.Guide;
            set => Page = value ? DashboardPage.Guide : DashboardPage.Progression;
        }
        public enum DashboardPage { Progression, Guide, Hatsu, Quests, Bag }
        public DashboardPage Page { get; set; }

        public void OpenGuide()
        {
            if (Paused) return;
            GuidePage = true;
            DashboardOpen = true;
        }
        /// <summary>Pause menu open: time is stopped and gameplay input ignored.</summary>
        public bool Paused { get; set; }
        /// <summary>True while any full-screen UI owns the mouse and keyboard.</summary>
        /// <summary>The launch title screen is up (see TitleScreen).</summary>
        public bool TitleOpen { get; set; }
        public bool InputBlocked => DashboardOpen || Paused || TitleOpen || DialogueBox.IsOpen || EndingOpen || CheatsOpen || NenInterviewOpen || Shop.Current != null;
        /// <summary>Kite's Nen interview at the Water Divination glass (a created Hunter's first divination).</summary>
        public bool NenInterviewOpen { get; set; }
        /// <summary>The , + . cheat menu is open (see CheatMenu).</summary>
        public bool CheatsOpen { get; set; }
        /// <summary>The ending screen is up (see EndingScreen).</summary>
        public bool EndingOpen { get; set; }
        bool? helpChoice;
        /// <summary>
        /// The controls card on the right of the HUD. Up by default only for a new Hunter's first ten minutes; after that
        /// it's F1 (the vitals card says so), so the big block of text doesn't sit over every scene.
        /// </summary>
        public bool ShowHelp
        {
            get => helpChoice ?? (Progression == null || Progression.State.activePlaySeconds < 600);
            set => helpChoice = value;
        }
        public bool IsResting { get; set; }
        public TrainingReport LastTrainingReport { get; private set; }
        public CombatReport LastCombatReport { get; private set; }
        public IReadOnlyList<Notice> Notices => notices;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (config == null) config = ProgressionConfig.CreateRuntimeDefault();

            Saves = SaveService.ForSlot(SaveService.ActiveSlot);
            PlayerState state = null;
            string error = null;
            if (loadSaveOnStart && Saves.TryLoad(out state, out error))
                PushNotice("Save loaded. (No progress is gained while the game is closed.)");
            else
            {
                if (error != null) PushNotice("Save could not be loaded (backed up as .corrupt): " + error, 8f);
                state = PlayerState.CreateNew();
            }

            Progression = new ProgressionService(config, state);
            Progression.ExerciseApplied += OnExerciseApplied;
            if (GetComponent<HitFeedback>() == null) gameObject.AddComponent<HitFeedback>();
            if (GetComponent<ImpactEffects>() == null) gameObject.AddComponent<ImpactEffects>();
            if (GetComponent<DamageNumbers>() == null) gameObject.AddComponent<DamageNumbers>();
            if (GetComponent<TitleScreen>() == null) gameObject.AddComponent<TitleScreen>();
            if (GetComponent<MusicDirector>() == null) gameObject.AddComponent<MusicDirector>();
            if (GetComponent<DialogueBox>() == null) gameObject.AddComponent<DialogueBox>();
            if (GetComponent<EndingScreen>() == null) gameObject.AddComponent<EndingScreen>();
            if (GetComponent<CheatMenu>() == null) gameObject.AddComponent<CheatMenu>();
            if (GetComponent<QuestTracker>() == null) gameObject.AddComponent<QuestTracker>();
            if (GetComponent<HunterExam>() == null) gameObject.AddComponent<HunterExam>();
            if (GetComponent<LootDrops>() == null) gameObject.AddComponent<LootDrops>();
            Progression.Notice += text => PushNotice(text, 5f);
            RedirectToSavedArea();
        }

        /// <summary>Loading a save (or a slot) that belongs to another area loads that area's scene instead.</summary>
        void RedirectToSavedArea()
        {
            var s = Progression.State;
            if (string.IsNullOrEmpty(s.area))
            {
                s.area = Areas.Hometown;
                s.hasPosition = false; // a position from the old single map means nothing on the island
            }
            string here = Areas.Current;
            if (here == null || here == Areas.Exam && Areas.PendingExam) return;
            if (here != s.area && Areas.SceneAvailable(s.area))
            {
                leavingScene = true;
                SceneManager.LoadScene(Areas.SceneFor(s.area));
            }
        }

        void Start()
        {
            if (leavingScene || player == null) return;
            var s = Progression.State;
            string spawnId = Areas.TakePendingSpawn();
            if (spawnId == null && s.hasPosition && Areas.Current == s.area && OnSolidGround(s.position))
            {
                player.Motor.Teleport(s.position, s.yaw);
                return;
            }
            var spawn = AreaSpawn.Find(spawnId ?? AreaSpawn.Start);
            if (spawn != null) player.Motor.Teleport(spawn.transform.position + Vector3.up * 1.05f, spawn.transform.eulerAngles.y);
        }

        /// <summary>
        /// Whether a saved position is standing on something rather than buried in a hill or hanging over nothing
        /// (saves from before the areas split, or a bad teleport). Otherwise the player starts at the area's spawn.
        /// </summary>
        static bool OnSolidGround(Vector3 position)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain != null && terrain.terrainData != null
                && terrain.SampleHeight(position) + terrain.transform.position.y > position.y + 1.5f)
                return false; // under the hillside
            return Physics.Raycast(position + Vector3.up * 1.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Fell out of the world (through the ground, off an edge): back to the area's start.</summary>
        void RescueFromVoid()
        {
            if (player == null || player.transform.position.y > -30f) return;
            var spawn = AreaSpawn.Find(AreaSpawn.Start);
            if (spawn == null) return;
            player.Motor.Teleport(spawn.transform.position + Vector3.up * 1.05f, spawn.transform.eulerAngles.y);
            PushNotice("You found your way back.", 2.5f);
        }

        /// <summary>Saves and loads another area (see <see cref="Areas.Travel"/>). The exam site isn't saved as your area.</summary>
        public void TravelTo(string area)
        {
            if (area != Areas.Exam)
            {
                Progression.State.area = area;
                Progression.State.hasPosition = false;
            }
            if (SaveService.Started(Progression.State)) Save();
            leavingScene = true;
            SetPaused(false);
            DashboardOpen = false;
            SceneManager.LoadScene(Areas.SceneFor(area));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            RescueFromVoid();
            Progression.TickActiveTime(dt, IsResting);
            notices.RemoveAll(n => Time.unscaledTime > n.expires);

            var input = player != null ? player.Input : null;
            // Typing in a text field (the Hatsu editor, a name) mustn't trigger the hotkeys.
            bool typing = GUIUtility.keyboardControl != 0;
            if (input != null && !TitleOpen && !DialogueBox.IsOpen && !EndingOpen && !CheatsOpen && !typing)
            {
                if (input.PausePressed) SetPaused(!Paused);
                if (input.DashboardPressed && !Paused) DashboardOpen = !DashboardOpen;
                if (input.QuestsPressed && !Paused)
                {
                    bool showing = DashboardOpen && Page == DashboardPage.Quests;
                    Page = DashboardPage.Quests;
                    DashboardOpen = !showing;
                }
                if (input.HelpPressed) ShowHelp = !ShowHelp;
                if (input.SavePressed && Save()) PushNotice("Game saved.");
                if (input.LoadPressed) ReloadFromDisk();
            }

            autosaveTimer += dt;
            if (autosaveTimer >= autosaveInterval)
            {
                autosaveTimer = 0f;
                Save();
            }
        }

        void OnApplicationQuit() => Save();

        public void SetPaused(bool paused)
        {
            Paused = paused;
            if (paused) DashboardOpen = false;
            Time.timeScale = paused ? 0f : 1f; // HitFeedback takes timeScale back over once unpaused
        }

        public bool Save()
        {
            if (leavingScene || Progression == null) return false;
            // Positions are only saved in the area the save belongs to (the exam site never is: leaving mid-exam = home).
            if (player != null && Areas.Current != null && Areas.Current == Areas.Of(Progression.State))
                Progression.CapturePosition(player.transform.position, player.transform.eulerAngles.y);
            try
            {
                Saves.Save(Progression.State);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                PushNotice("Save failed: " + e.Message, 8f);
                return false;
            }
        }

        /// <summary>Discards unsaved progress and reloads the scene from the save file.</summary>
        public void ReloadFromDisk()
        {
            if (!Saves.Exists)
            {
                PushNotice("No save file yet.");
                return;
            }
            leavingScene = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Saves and goes back to the title screen (to switch Hunters, or just to see it again).</summary>
        public void ReturnToTitle()
        {
            if (SaveService.Started(Progression.State)) Save();
            leavingScene = true;
            SetPaused(false);
            TitleScreen.RequestTitle();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Saves this Hunter and reloads into another save slot (an empty slot opens the creator).</summary>
        public void SwitchSlot(int slot)
        {
            if (SaveService.Started(Progression.State)) Save(); // don't leave an untouched slot looking used
            leavingScene = true;
            SetPaused(false);
            SaveService.ActiveSlot = slot;
            TitleScreen.RequestSlot(SaveService.Started(SaveService.Peek(slot)));
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Starts over with a fresh character (the pause menu's Reset progress). Settings are kept.</summary>
        public void DeleteSaveAndRestart()
        {
            leavingScene = true;
            SetPaused(false); // timeScale survives the reload
            Saves.Delete();
            PlayerPrefs.DeleteKey(ArenaController.TierPref);
            TitleScreen.RequestNewGame();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public event Action<CombatReport> CombatReported;

        public void ReportCombat(CombatReport report)
        {
            LastCombatReport = report;
            CombatReported?.Invoke(report);
            Progression.RecordCombat(report.tierId, report.won, report.duration, report.headline);
            PushNotice(report.headline + " — the journal (Tab) breaks it down.", 6f);
            Save();
        }

        void OnExerciseApplied(TrainingReport report)
        {
            LastTrainingReport = report;
            PushNotice(report.Headline, 5f);
            Save();
        }

        public void PushNotice(string text, float duration = 4f)
        {
            notices.Add(new Notice { text = text, expires = Time.unscaledTime + duration });
            if (notices.Count > 6) notices.RemoveAt(0);
        }
    }
}
