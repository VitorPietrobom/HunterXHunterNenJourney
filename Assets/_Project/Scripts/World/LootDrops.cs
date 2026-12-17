using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Fallen opponents leave a pouch with what their tier drops (<see cref="LootTables"/>). Walk over it to pick it up;
    /// it fades after a while. Lives on the GameSession.
    /// </summary>
    public class LootDrops : MonoBehaviour
    {
        readonly System.Random rng = new System.Random();

        void OnEnable() => EnemyController.AnyDefeated += OnDefeated;
        void OnDisable() => EnemyController.AnyDefeated -= OnDefeated;

        void OnDefeated(EnemyController enemy)
        {
            if (enemy == null) return;
            var loot = LootTables.Roll(enemy.TierId, rng);
            if (loot.IsEmpty) return;
            LootPouch.Spawn(enemy.transform.position, loot);
        }
    }
}
