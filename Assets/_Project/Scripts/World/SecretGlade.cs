using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A hidden glade deep in the woods. The first time you step into it you find what someone left at the old
    /// shrine: Jenny and the satisfaction of a Hunter's discovery.
    /// </summary>
    public class SecretGlade : MonoBehaviour
    {
        public const string Found = "glade_found";
        [SerializeField] float radius = 7f;
        [SerializeField] int jenny = 1500;

        void Update()
        {
            var session = GameSession.Instance;
            if (session == null || session.Player == null || session.TitleOpen) return;
            var p = session.Progression;
            if (p.HasHeardStory(Found)) { enabled = false; return; }
            Vector3 d = session.Player.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude > radius) return;
            p.MarkStory(Found);
            p.State.jenny += jenny;
            p.NotifyChanged();
            Encounter.GrantXp(60f, transform.position + Vector3.up * 1.5f);
            ImpactEffects.TrainingComplete(transform.position + Vector3.up, 1f);
            session.PushNotice($"A hidden glade! Under the old shrine someone left a pouch: +{jenny:N0} Jenny. A Hunter finds what others walk past.", 6f);
            session.Save();
            enabled = false;
        }
    }
}
