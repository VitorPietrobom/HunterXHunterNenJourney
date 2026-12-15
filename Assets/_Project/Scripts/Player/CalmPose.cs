using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The shared idle clip is a fighting stance. With no fight nearby, standing still eases the guard down: arms
    /// hang loose and the elbows soften, through Unity's muscle space on top of the animation. Any threat, action or
    /// movement brings the guard straight back.
    /// </summary>
    [DefaultExecutionOrder(-20)] // before ProceduralMotion adds its lean and breathing on top
    public class CalmPose : MonoBehaviour
    {
        const float ThreatRange = 22f;

        PlayerContext player;
        PlayerAnimator owner;
        Animator animator;
        HumanPoseHandler handler;
        HumanPose pose;
        int[] muscles;
        float[] relaxed;
        float weight;

        static readonly (string name, float value)[] Targets =
        {
            ("Left Shoulder Down-Up", -0.1f), ("Right Shoulder Down-Up", -0.1f),
            ("Left Arm Down-Up", -0.55f), ("Right Arm Down-Up", -0.55f),
            ("Left Arm Front-Back", 0.12f), ("Right Arm Front-Back", 0.12f),
            ("Left Arm Twist In-Out", 0f), ("Right Arm Twist In-Out", 0f),
            ("Left Forearm Stretch", 0.72f), ("Right Forearm Stretch", 0.72f),
            ("Left Hand Down-Up", 0f), ("Right Hand Down-Up", 0f),
            ("Spine Front-Back", 0.05f), ("Chest Front-Back", 0.02f),
        };

        public void Bind(PlayerContext context, PlayerAnimator animation)
        {
            player = context;
            owner = animation;
            animator = GetComponent<Animator>();
            handler?.Dispose();
            handler = null;
            weight = 0f;
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return;
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var names = HumanTrait.MuscleName;
            muscles = new int[Targets.Length];
            relaxed = new float[Targets.Length];
            for (int i = 0; i < Targets.Length; i++)
            {
                muscles[i] = System.Array.IndexOf(names, Targets[i].name);
                relaxed[i] = Targets[i].value;
            }
        }

        void OnDestroy() => handler?.Dispose();

        bool Calm()
        {
            if (player == null || owner == null || !owner.IdleState || owner.CurrentPose != PlayerPose.None) return false;
            var combat = player.Combat;
            if (combat.IsBlocking || combat.IsAttacking || combat.IsDefeated || combat.LockTarget != null) return false;
            if (player.Aura != null && (player.Aura.RenActive || player.Aura.GyoActive)) return false;
            foreach (var e in EnemyController.All)
                if (e != null && e.IsActive && !e.IsDefeated
                    && (e.transform.position - player.transform.position).sqrMagnitude < ThreatRange * ThreatRange)
                    return false;
            return true;
        }

        void LateUpdate()
        {
            if (handler == null || !animator.isActiveAndEnabled) return;
            bool calm = Calm();
            // Lower the guard slowly; raise it fast.
            weight = Mathf.MoveTowards(weight, calm ? 1f : 0f, Time.deltaTime * (calm ? 1.4f : 6f));
            if (weight <= 0.001f) return;
            // SetHumanPose places the body from its own normalised root, which doesn't survive the model's scaling:
            // keep the hips exactly where the animation (and the foot IK) put them.
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 hipPosition = hips.position;
            Quaternion hipRotation = hips.rotation;
            handler.GetHumanPose(ref pose);
            float w = weight * weight * (3f - 2f * weight);
            for (int i = 0; i < muscles.Length; i++)
                if (muscles[i] >= 0) pose.muscles[muscles[i]] = Mathf.Lerp(pose.muscles[muscles[i]], relaxed[i], w);
            handler.SetHumanPose(ref pose);
            hips.SetPositionAndRotation(hipPosition, hipRotation);
        }
    }
}
