using UnityEngine;

namespace HunterAwakening
{
    /// <summary>The exam site's layout for <see cref="HunterExam"/>: the Marathon's checkpoints in order, where the
    /// swamp beasts appear, and the duel on the tower (the examinee waits there, switched off, until the duel).</summary>
    public class ExamCourse : MonoBehaviour
    {
        [SerializeField] Transform[] checkpoints = new Transform[0];
        [SerializeField] Transform[] beastSpawns = new Transform[0];
        [SerializeField] Transform duelSpot;
        [SerializeField] Transform examineeSpot;
        [SerializeField] EnemyController examinee;
        [Tooltip("The modelled swamp beast (switched off): each Wilds beast is a copy of it.")]
        [SerializeField] GameObject beastModel;

        public Transform[] Checkpoints => checkpoints;
        public Transform[] BeastSpawns => beastSpawns;
        public Transform DuelSpot => duelSpot;
        public Transform ExamineeSpot => examineeSpot;
        public EnemyController Examinee => examinee;
        public GameObject BeastModel => beastModel;

#if UNITY_EDITOR
        public void Configure(Transform[] checkpoints, Transform[] beastSpawns, Transform duelSpot, Transform examineeSpot, EnemyController examinee)
        {
            this.checkpoints = checkpoints;
            this.beastSpawns = beastSpawns;
            this.duelSpot = duelSpot;
            this.examineeSpot = examineeSpot;
            this.examinee = examinee;
        }

        public void SetBeastModel(GameObject model) => beastModel = model;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f);
            for (int i = 1; i < checkpoints.Length; i++)
                if (checkpoints[i - 1] != null && checkpoints[i] != null) Gizmos.DrawLine(checkpoints[i - 1].position, checkpoints[i].position);
        }
#endif
    }
}
