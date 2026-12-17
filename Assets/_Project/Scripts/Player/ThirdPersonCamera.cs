using UnityEngine;

namespace HunterAwakening
{
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] InputReader input;
        [SerializeField] float distance = 5.5f;
        [SerializeField] float minDistance = 1f;
        [SerializeField] float pivotHeight = 0.7f;
        [SerializeField] float sensitivity = 0.12f;
        [SerializeField] float minPitch = -30f;
        [SerializeField] float maxPitch = 70f;
        [SerializeField] float collisionRadius = 0.25f;
        [SerializeField] LayerMask collisionMask = ~0;

        [SerializeField] float shakeMagnitude = 0.35f;
        [SerializeField] float shakeDecay = 2.2f;

        [Header("Speed")]
        [Tooltip("Extra field of view at full speed (a sense of speed, and more room to see what's coming).")]
        [SerializeField] float speedFov = 14f;
        [Tooltip("Extra distance at full speed.")]
        [SerializeField] float speedDistance = 1f;
        [Tooltip("Speeds (m/s) where the effect starts and where it's full.")]
        [SerializeField] float speedFovFrom = 7f, speedFovFull = 26f;

        static float trauma;
        float yaw;
        float pitch = 15f;

        /// <summary>Adds camera trauma (0..1). Shake strength is trauma², so small hits stay subtle.</summary>
        public static void AddShake(float amount) => trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount));

        static float zoomAmount, zoomStart, zoomSeconds;

        /// <summary>
        /// A dramatic zoom (Hatsu: nen.zoom): positive pushes in (narrower view), negative pulls out; it eases in fast,
        /// holds, then eases back over <paramref name="seconds"/>.
        /// </summary>
        public static void Zoom(float amount, float seconds)
        {
            zoomAmount = Mathf.Clamp(amount, -1f, 1f);
            zoomStart = Time.unscaledTime;
            zoomSeconds = Mathf.Clamp(seconds, 0.1f, 6f);
        }

        static float ZoomFov(float fov)
        {
            if (zoomSeconds <= 0f) return 0f;
            float k = (Time.unscaledTime - zoomStart) / zoomSeconds;
            if (k >= 1f) { zoomSeconds = 0f; return 0f; }
            float env = Mathf.Min(1f, k / 0.12f) * Mathf.Clamp01((1f - k) / 0.4f);
            env = env * env * (3f - 2f * env);
            return -zoomAmount * fov * 0.45f * env;
        }

        /// <summary>Mouse sensitivity multiplier from the settings menu.</summary>
        public static float SensitivityScale { get; set; } = 1f;
        public static bool InvertY { get; set; }
        /// <summary>
        /// Sideways framing, as a fraction of the camera distance: positive moves the camera right, so the player sits
        /// left of centre. Set by menus that cover the right half of the screen.
        /// </summary>
        public static float FrameShift { get; set; }
        float frameShift;
        float dodge;

        PlayerCombat combat;
        Camera cam;
        float baseFov;
        float smoothedSpeed;
        Vector3 lastTargetPosition;
        float pivotY;
        float currentDistance;
        bool hasFollowState;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Start()
        {
            cam = GetComponent<Camera>();
            if (cam != null) baseFov = cam.fieldOfView;
            if (target != null) combat = target.GetComponent<PlayerCombat>();
            if (target != null) yaw = target.eulerAngles.y;
        }

        void LateUpdate()
        {
            if (target == null) return;
            bool uiOpen = GameSession.Instance != null && GameSession.Instance.InputBlocked;
            Cursor.lockState = uiOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = uiOpen;

            // On the title screen the camera slowly circles the player.
            if (GameSession.Instance != null && GameSession.Instance.TitleOpen) yaw += 7f * Time.unscaledDeltaTime;
            var lockTarget = combat != null ? combat.LockTarget : null;
            if (!uiOpen && lockTarget != null)
            {
                // Locked on: swing behind the player so both fighters stay in frame.
                Vector3 to = lockTarget.transform.position - target.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    float blend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
                    yaw = Mathf.LerpAngle(yaw, bearing, blend);
                    pitch = Mathf.Lerp(pitch, 14f, blend);
                }
            }
            else if (!uiOpen && input != null)
            {
                Vector2 look = input.Look;
                float s = sensitivity * SensitivityScale;
                yaw += look.x * s;
                pitch = Mathf.Clamp(pitch - look.y * s * (InvertY ? -1f : 1f), minPitch, maxPitch);
            }

            float dt = Time.unscaledDeltaTime;
            Vector3 position = target.position;
            Vector3 moved = position - lastTargetPosition;
            // A teleport (respawn, blink, cheat) or the first frame: snap instead of smoothing across the jump.
            if (!hasFollowState || moved.sqrMagnitude > 64f)
            {
                hasFollowState = true;
                pivotY = position.y;
                currentDistance = distance;
                smoothedSpeed = 0f;
                moved = Vector3.zero;
            }
            lastTargetPosition = position;

            // How fast the player is going (flat), smoothed so steps and stops don't make the view pump.
            moved.y = 0f;
            float speed = Time.deltaTime > 1e-5f ? moved.magnitude / Time.deltaTime : 0f;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, Mathf.Min(speed, 40f), 1f - Mathf.Exp(-4f * dt));
            float fast = Mathf.Clamp01(Mathf.InverseLerp(speedFovFrom, speedFovFull, smoothedSpeed));
            if (cam != null) cam.fieldOfView = baseFov + speedFov * fast * fast * (3f - 2f * fast) + ZoomFov(baseFov);

            // Follow height smoothly: at a sprint every bump in the ground would otherwise shake the whole view.
            pivotY = Mathf.Lerp(pivotY, position.y, 1f - Mathf.Exp(-12f * dt));
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pivot = new Vector3(position.x, pivotY, position.z) + Vector3.up * pivotHeight;
            Vector3 back = rotation * Vector3.back;
            float wanted = distance + speedDistance * fast;
            float d = wanted;
            // The nearest real obstacle behind the player. Characters (the player, opponents, dummies) don't count:
            // one running past would make the camera lunge in and out.
            int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, back, hits, wanted, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                // Bodies under physics (a ragdoll lying there) don't count either.
                if (h.collider is CharacterController || h.rigidbody != null || h.distance <= 0f) continue;
                d = Mathf.Min(d, Mathf.Max(minDistance, h.distance));
            }
            // Pull in at once (never look through a wall), ease back out (no popping when an obstacle flicks past).
            currentDistance = d < currentDistance ? d : Mathf.Lerp(currentDistance, d, 1f - Mathf.Exp(-4f * dt));
            d = currentDistance;

            Vector3 shake = Vector3.zero;
            if (trauma > 0f)
            {
                float t = Time.unscaledTime * 25f;
                float strength = trauma * trauma * shakeMagnitude;
                shake = new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * (2f * strength);
                trauma = Mathf.Max(0f, trauma - shakeDecay * Time.unscaledDeltaTime);
            }

            // A menu that covers one side of the screen (the creator's form on the right) slides the view sideways, so the
            // player stays framed in the open half.
            frameShift = Mathf.Lerp(frameShift, FrameShift, 1f - Mathf.Exp(-6f * dt));
            Vector3 side = rotation * Vector3.right * (frameShift * d + Dodge(pivot, pivot + back * d, rotation, dt));
            transform.SetPositionAndRotation(pivot + back * d + side + rotation * shake, rotation);
            HideBodiesAroundCamera();
        }

        /// <summary>
        /// How far to slide the view sideways so a foe standing between the camera and the player doesn't hide them.
        /// Measured from the unshifted view, so the slide doesn't undo itself; eases in and out; stops at walls.
        /// </summary>
        float Dodge(Vector3 pivot, Vector3 eye, Quaternion rotation, float dt)
        {
            const float Shift = 1.5f;
            Vector3 right = rotation * Vector3.right;
            float want = 0f;
            foreach (var e in EnemyController.All)
            {
                if (e == null || !e.isActiveAndEnabled || !e.IsActive) continue;
                int side = BlockingSide(pivot, eye, right, e.transform.position + Vector3.up * 1f);
                if (side == 0) continue;
                want = -side * Shift; // away from the side the foe is on
                break;
            }
            dodge = Mathf.Lerp(dodge, want, 1f - Mathf.Exp(-3.5f * dt));
            if (Mathf.Abs(dodge) < 0.01f) return dodge = 0f;
            // Never slide into a wall.
            Vector3 dir = right * Mathf.Sign(dodge);
            if (Physics.SphereCast(eye, collisionRadius, dir, out var hit, Mathf.Abs(dodge), collisionMask, QueryTriggerInteraction.Ignore)
                && !(hit.collider is CharacterController) && hit.rigidbody == null)
                return Mathf.Sign(dodge) * Mathf.Max(0f, hit.distance - 0.05f);
            return dodge;
        }

        /// <summary>
        /// Whether a body stands between the camera (<paramref name="eye"/>) and the player (<paramref name="pivot"/>):
        /// 0 if not, else +1 / -1 for the side of the sight line it's on (along <paramref name="right"/>).
        /// </summary>
        public static int BlockingSide(Vector3 pivot, Vector3 eye, Vector3 right, Vector3 body)
        {
            Vector3 seg = pivot - eye;
            float len2 = seg.sqrMagnitude;
            if (len2 < 0.01f) return 0;
            float t = Vector3.Dot(body - eye, seg) / len2;
            if (t <= 0.02f || t >= 0.85f) return 0; // behind the camera, or level with / past the player
            Vector3 off = body - (eye + seg * t);
            float across = Vector3.Dot(off, right);
            if (Mathf.Abs(across) > 0.75f || Mathf.Abs(off.y) > 1.2f) return 0;
            return across >= 0f ? 1 : -1;
        }

        readonly System.Collections.Generic.Dictionary<EnemyController, Renderer[]> bodies =
            new System.Collections.Generic.Dictionary<EnemyController, Renderer[]>();
        readonly System.Collections.Generic.List<EnemyController> gone = new System.Collections.Generic.List<EnemyController>();

        /// <summary>
        /// The camera ignores characters on purpose (one running past mustn't make it lunge in), so it can end up
        /// inside an opponent, who then filled the screen as a chopped-up shell. While the camera is inside one, that
        /// body isn't drawn.
        /// </summary>
        void HideBodiesAroundCamera()
        {
            Vector3 eye = transform.position;
            foreach (var e in EnemyController.All)
            {
                if (e == null) continue;
                if (!bodies.TryGetValue(e, out var parts)) bodies[e] = parts = e.GetComponentsInChildren<Renderer>(true);
                bool inside = false;
                foreach (var r in parts)
                {
                    // The body itself decides (auras and effects around it reach much further than the body does).
                    if (!(r is SkinnedMeshRenderer) || !r.enabled) continue;
                    var b = r.bounds;
                    b.Expand(0.3f);
                    if (b.Contains(eye)) { inside = true; break; }
                }
                foreach (var r in parts)
                    if (r != null && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) r.forceRenderingOff = inside;
            }
            // Forget foes that are gone (and make sure nothing stays hidden).
            gone.Clear();
            foreach (var kv in bodies)
                if (kv.Key == null || !EnemyController.All.Contains(kv.Key))
                {
                    if (kv.Value != null) foreach (var r in kv.Value) if (r != null) r.forceRenderingOff = false;
                    gone.Add(kv.Key);
                }
            foreach (var g in gone) bodies.Remove(g);
        }
    }
}
