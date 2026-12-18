using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A sparring opponent's fixed stats. Tiers never scale with the player (GDD §8.3): weaker tiers stay weak, stronger
    /// ones stay dangerous until the player earns the ability to handle them.
    /// </summary>
    [Serializable]
    public class RivalTier
    {
        public string id = "rival";
        public string displayName = "Sparring Rival";
        public float maxHealth = 240f;
        public float moveSpeed = 3.4f;
        public float attackDamage = 24f;
        public float telegraphTime = 0.8f;
        public float recoveryTime = 1f;
        public float attackCooldown = 1.1f;
        [Range(0f, 1f)] public float baseGuardChance = 0.2f;
        [Range(0f, 0.9f)] public float damageReduction = 0.1f;
        [Tooltip("Ren output (aura/s) this opponent can face without hesitating.")]
        public float presence = 16f;
        public float attackRange = 2.1f;
        [Tooltip("Hunter XP for beating this opponent.")]
        public float xp = 20f;
        [Tooltip("Strikes in one flurry: after the first, quicker follow-ups come before it recovers.")]
        public int chain = 1;
        [Tooltip("Chance an attack is a power strike: a longer, red wind-up that crushes a guard. Dodge it.")]
        [Range(0f, 1f)] public float powerChance;
        [Tooltip("Keeps its distance and throws stones (still swings when you get close).")]
        public bool ranged;

        /// <summary>A copy made tougher: more health and damage, and more XP for the trouble.</summary>
        public RivalTier Scaled(float health, float damage, float xpFactor)
        {
            var t = (RivalTier)MemberwiseClone();
            t.maxHealth *= health;
            t.attackDamage *= damage;
            t.presence *= damage;
            t.xp *= xpFactor;
            return t;
        }

        /// <summary>
        /// A scene's tier list brought up to date: tiers added to <see cref="Defaults"/> since the scene was built are
        /// slotted in at their place on the ladder, while the scene's own values for existing tiers are kept (and any
        /// extra tiers it has stay at the end).
        /// </summary>
        public static RivalTier[] WithNewDefaults(RivalTier[] scene)
        {
            if (scene == null || scene.Length == 0) return Defaults();
            var result = new System.Collections.Generic.List<RivalTier>();
            var defaults = Defaults();
            foreach (var d in defaults)
            {
                var own = Array.Find(scene, t => t != null && t.id == d.id);
                result.Add(own ?? d);
            }
            foreach (var t in scene)
                if (t != null && !Array.Exists(defaults, d => d.id == t.id)) result.Add(t);
            return result.ToArray();
        }

        public static RivalTier[] Defaults() => new[]
        {
            new RivalTier { id = "rookie", displayName = "Rookie", maxHealth = 160f, moveSpeed = 3f, attackDamage = 14f,
                telegraphTime = 1f, recoveryTime = 1.2f, attackCooldown = 1.5f, baseGuardChance = 0.1f, damageReduction = 0f, presence = 10f, xp = 10f },
            // A big, slow street brawler: long wind-ups that hit like a truck. Teaches dodging.
            new RivalTier { id = "brawler", displayName = "Dock Brawler", maxHealth = 260f, moveSpeed = 2.6f, attackDamage = 30f,
                telegraphTime = 1.15f, recoveryTime = 1.4f, attackCooldown = 1.8f, baseGuardChance = 0.05f, damageReduction = 0.15f, presence = 9f, attackRange = 2.4f, xp = 15f, powerChance = 0.4f },
            // A quick street kid: barely any wind-up, light hits, folds when caught. Teaches reading and punishing.
            new RivalTier { id = "scrapper", displayName = "Street Scrapper", maxHealth = 150f, moveSpeed = 4.2f, attackDamage = 12f,
                telegraphTime = 0.55f, recoveryTime = 0.7f, attackCooldown = 0.8f, baseGuardChance = 0.3f, damageReduction = 0f, presence = 9f, xp = 15f, chain = 3 },
            // A lookout who'd rather not get close: keeps away and throws stones. Teaches closing the distance.
            new RivalTier { id = "thrower", displayName = "Harbour Lookout", maxHealth = 170f, moveSpeed = 3.3f, attackDamage = 13f,
                telegraphTime = 0.75f, recoveryTime = 0.9f, attackCooldown = 1.3f, baseGuardChance = 0.15f, damageReduction = 0f, presence = 10f, xp = 18f, ranged = true },
            // A boxer who covers up against almost everything: hit him as he recovers from a flurry, and mix your
            // attacks, because he reads anything you repeat. Teaches patience and variety.
            new RivalTier { id = "boxer", displayName = "Pier Boxer", maxHealth = 220f, moveSpeed = 3.2f, attackDamage = 19f,
                telegraphTime = 0.7f, recoveryTime = 1.1f, attackCooldown = 1.2f, baseGuardChance = 0.6f, damageReduction = 0.05f, presence = 12f, xp = 18f, chain = 2 },
            new RivalTier { id = "rival", displayName = "Sparring Rival", maxHealth = 240f, moveSpeed = 3.4f, attackDamage = 24f,
                telegraphTime = 0.8f, recoveryTime = 1f, attackCooldown = 1.1f, baseGuardChance = 0.2f, damageReduction = 0.1f, presence = 16f, xp = 20f, chain = 2 },
            // The best fighter on the island who doesn't use Nen: a bit of everything, and the last wall before the Veteran.
            new RivalTier { id = "champion", displayName = "Harbour Champion", maxHealth = 320f, moveSpeed = 3.7f, attackDamage = 27f,
                telegraphTime = 0.7f, recoveryTime = 0.9f, attackCooldown = 1f, baseGuardChance = 0.3f, damageReduction = 0.15f, presence = 18f, xp = 28f, chain = 3, powerChance = 0.25f },
            new RivalTier { id = "veteran", displayName = "Veteran Hunter", maxHealth = 380f, moveSpeed = 3.9f, attackDamage = 34f,
                telegraphTime = 0.62f, recoveryTime = 0.8f, attackCooldown = 0.9f, baseGuardChance = 0.3f, damageReduction = 0.2f, presence = 25f, xp = 40f, chain = 2, powerChance = 0.2f },
            new RivalTier { id = "elite", displayName = "Killua (Godspeed)", maxHealth = 600f, moveSpeed = 4.4f, attackDamage = 48f,
                telegraphTime = 0.5f, recoveryTime = 0.65f, attackCooldown = 0.7f, baseGuardChance = 0.35f, damageReduction = 0.3f, presence = 40f, xp = 70f, chain = 3, powerChance = 0.15f },
        };

        /// <summary>Chimera ant soldier (Bloster): big claws, slow wind-up, hits hard. <paramref name="m"/> scales a deeper squad.</summary>
        public static RivalTier AntSoldier(float m) => new RivalTier
        {
            id = "ant_soldier", displayName = "Chimera Ant Soldier", maxHealth = 200f * m, moveSpeed = 3.1f, attackDamage = 20f * m,
            telegraphTime = 0.95f, recoveryTime = 1.1f, attackCooldown = 1.7f, baseGuardChance = 0.15f, damageReduction = 0.1f,
            presence = 12f * m, attackRange = 2.7f, xp = 30f * m, powerChance = 0.3f,
        };

        /// <summary>Chimera ant grunt (the Koala): quick and fragile.</summary>
        public static RivalTier AntGrunt(float m) => new RivalTier
        {
            id = "ant_grunt", displayName = "Chimera Ant", maxHealth = 110f * m, moveSpeed = 3.7f, attackDamage = 11f * m,
            telegraphTime = 0.8f, recoveryTime = 1.1f, attackCooldown = 1.9f, baseGuardChance = 0.05f, damageReduction = 0f,
            presence = 8f * m, attackRange = 2f, xp = 12f * m,
        };

        /// <summary>Meruem, the King: the castle's final fight.</summary>
        public static RivalTier King() => new RivalTier
        {
            id = "king", displayName = "Meruem, the Chimera Ant King", maxHealth = 1000f, moveSpeed = 4.6f, attackDamage = 44f,
            telegraphTime = 0.55f, recoveryTime = 0.65f, attackCooldown = 0.8f, baseGuardChance = 0.3f, damageReduction = 0.25f,
            presence = 55f, attackRange = 2.4f, xp = 600f, chain = 2, powerChance = 0.25f,
        };
    }
}
