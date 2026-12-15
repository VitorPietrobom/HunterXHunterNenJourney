using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A wolf pack that roams the woods only at night. At dusk the wolves appear at their den and howl; they
    /// rush anyone who comes close (Zetsu hides you from them, as from anything), and give up if you lead them far
    /// away. At dawn the pack slinks off — the fallen come back the next night. Losing to them drags you back to the
    /// landing, like any other beating.
    /// </summary>
    public class WolfPack : MonoBehaviour
    {
        [SerializeField] EnemyController[] members;
        [SerializeField] Transform respawnPoint;
        [SerializeField] float aggroRadius = 13f, leashRadius = 38f;

        bool out_;
        bool engaged;
        PlayerContext player;

        public static RivalTier Tier() => new RivalTier
        {
            id = "wolf", displayName = "Forest Wolf", maxHealth = 120f, moveSpeed = 4.8f, attackDamage = 15f,
            telegraphTime = 0.7f, recoveryTime = 0.9f, attackCooldown = 1.5f, baseGuardChance = 0.05f, damageReduction = 0f,
            presence = 7f, attackRange = 2f, xp = 14f, powerChance = 0.15f,
        };

        public void Configure(EnemyController[] wolves, Transform respawn)
        {
            members = wolves;
            respawnPoint = respawn;
        }

        static bool Night => DayNight.Active && DayNight.Daylight < 0.15f;

        void Start()
        {
            foreach (var m in members)
            {
                m.ApplyTier(Tier());
                var wolf = m;
                wolf.Provoked += () => { if (out_) Rouse(); };
                wolf.Defeated += () => Encounter.GrantXp(Tier().xp, wolf.transform.position);
            }
            SetOut(false);
        }

        void SetOut(bool value)
        {
            out_ = value;
            foreach (var m in members)
            {
                if (value)
                {
                    m.gameObject.SetActive(true);
                    m.ResetToIdle(); // back at the den, healed
                    if (m.TryGetComponent(out CharacterController cc)) cc.enabled = true;
                    m.transform.rotation = Quaternion.Euler(0f, m.transform.eulerAngles.y, 0f);
                }
                else m.gameObject.SetActive(false);
            }
        }

        void Update()
        {
            var session = GameSession.Instance;
            if (session == null || session.Player == null) return;
            player = session.Player;
            bool anyActive = false;
            foreach (var m in members) if (m.IsActive) anyActive = true;

            if (Night && !out_)
            {
                SetOut(true);
                if (Flat(player.transform.position - transform.position) < 80f) ImpactEffects.Howl();
            }
            else if (!Night && out_ && !anyActive) SetOut(false);
            if (!out_ || session.TitleOpen) return;

            float aggro = player.Aura != null && player.Aura.ZetsuActive
                ? Mathf.Min(aggroRadius, StatEffects.ZetsuDetectionRange(session.Progression.GetMastery(TechniqueId.Zetsu)))
                : aggroRadius;
            foreach (var m in members)
            {
                if (!m.gameObject.activeInHierarchy || m.IsDefeated) continue;
                if (m.IsActive)
                {
                    if (Flat(player.transform.position - m.SpawnPosition) > leashRadius)
                    {
                        m.ResetToIdle();
                        session.PushNotice("The wolf breaks off and lopes back into the dark.", 2f);
                    }
                }
                else if (!player.Health.IsDead && Flat(player.transform.position - m.transform.position) <= aggro) Rouse();
            }
            // However the fight started (a wolf spotted you, or you hit one), the whole pack is in it.
            if (!engaged && anyActive) Rouse();
            if (engaged && !anyActive) Disengage();
        }

        /// <summary>The pack turns on the player: watch for their defeat and bring every wolf in.</summary>
        void Rouse()
        {
            if (player == null || player.Health.IsDead) return;
            if (!engaged)
            {
                engaged = true;
                player.Health.Died += OnPlayerDied;
                GameSession.Instance.PushNotice("Wolves! Glowing eyes close in from the dark.", 2.5f);
                ImpactEffects.Howl();
            }
            // The whole pack comes.
            foreach (var w in members)
                if (w.gameObject.activeInHierarchy && !w.IsActive && !w.IsDefeated) w.Engage(player.Combat);
        }

        void OnDestroy() => Disengage(); // leaving the area mid-fight

        void Disengage()
        {
            engaged = false;
            if (player != null) player.Health.Died -= OnPlayerDied;
        }

        void OnPlayerDied()
        {
            foreach (var m in members)
                if (m.IsActive) m.ResetToIdle();
            if (player.Health.IsDead)
            {
                player.Health.RestoreFraction(0.5f);
                if (respawnPoint != null) player.Motor.Teleport(respawnPoint.position, respawnPoint.eulerAngles.y);
                GameSession.Instance.Progression.AddExertion(10f);
                GameSession.Instance.PushNotice("The wolves dragged you down. You woke at the landing, sore and lucky.", 6f);
            }
            Disengage();
        }

        static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }
    }
}
