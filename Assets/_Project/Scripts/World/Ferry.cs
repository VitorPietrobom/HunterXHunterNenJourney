using System;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The ferry at an area's dock: pick a destination with [ / ], pay the fare in Jenny and sail. The way home to the
    /// island is always free, so nobody is stranded.
    /// </summary>
    public class Ferry : Interactable
    {
        [Serializable]
        public struct Route
        {
            public string area;
            public long fare;
        }

        [SerializeField] Route[] routes = Array.Empty<Route>();
        int choice;

        public override string GetPrompt()
        {
            if (routes.Length == 0) return "";
            var r = routes[choice];
            string fare = r.fare > 0 ? $"{r.fare:N0} J (you have {Progression.State.jenny:N0})" : "free";
            string more = routes.Length > 1 ? "  ([ / ] other destinations)" : "";
            return $"[E] Take the ferry to {Areas.DisplayName(r.area)} — {fare}{more}";
        }

        public override void Adjust(int delta)
        {
            if (routes.Length > 0) choice = (choice + delta + routes.Length) % routes.Length;
        }

        public override void Interact(PlayerContext player)
        {
            if (routes.Length == 0) return;
            var r = routes[choice];
            var state = Progression.State;
            if (state.jenny < r.fare)
            {
                Session.PushNotice($"The ferry to {Areas.DisplayName(r.area)} costs {r.fare:N0} Jenny. Quests pay Jenny.", 4f);
                return;
            }
            state.jenny -= r.fare;
            Areas.Travel(r.area, AreaSpawn.Dock);
        }

#if UNITY_EDITOR
        public void SetRoutes(params Route[] value) => routes = value;
#endif
    }
}
