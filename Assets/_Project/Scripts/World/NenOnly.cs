using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Keeps the Nen stations (Meditation Stone, aura mats, Water Divination, Gyo stones) out of the world until the
    /// player has seen Nen (<see cref="Quests.NenKnown"/>). A new Hunter sees only the gyms: nothing hints at Nen.
    /// Sits on an always-active parent and switches its children.
    /// </summary>
    public class NenOnly : MonoBehaviour
    {
        bool? shown;
        float nextCheck;

        void Update()
        {
            if (Time.unscaledTime < nextCheck && shown.HasValue) return;
            nextCheck = Time.unscaledTime + 0.5f;
            var p = GameSession.Instance != null ? GameSession.Instance.Progression : null;
            bool show = p != null && Quests.NenKnown(p);
            if (shown == show) return;
            shown = show;
            foreach (Transform child in transform) child.gameObject.SetActive(show);
        }
    }
}
