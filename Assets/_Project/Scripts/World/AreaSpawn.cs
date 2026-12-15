using UnityEngine;

namespace HunterAwakening
{
    /// <summary>A named arrival point in an area scene: where the ferry docks, where a new Hunter starts, and so on.</summary>
    public class AreaSpawn : MonoBehaviour
    {
        public const string Start = "start", Dock = "dock", ExamReturn = "exam_return", ExamStart = "exam_start";

        [SerializeField] string id = Start;
        public string Id => id;

        public static AreaSpawn Find(string id)
        {
            AreaSpawn fallback = null;
            foreach (var spawn in FindObjectsByType<AreaSpawn>(FindObjectsInactive.Exclude))
            {
                if (spawn.id == id) return spawn;
                if (spawn.id == Start) fallback = spawn;
            }
            return fallback;
        }

#if UNITY_EDITOR
        public void SetId(string value) => id = value;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f);
            Gizmos.DrawWireSphere(transform.position, 0.5f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward);
        }
#endif
    }
}
