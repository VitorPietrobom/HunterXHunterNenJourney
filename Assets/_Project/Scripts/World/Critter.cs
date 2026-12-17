using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// Wildlife in the woods: it grazes and wanders near home, and bolts when you come near. How near depends on how
    /// you come: sprinting spooks it from far off, walking from closer, creeping (moving slowly) lets you right up —
    /// and in Zetsu it barely notices you. Reaching arm's length of a deer without spooking it is the hermit's test.
    /// </summary>
    public class Critter : MonoBehaviour
    {
        public const string DeerTouched = "deer_touched";

        [SerializeField] Quadruped.Kind kind;

        public bool IsDeer => kind == Quadruped.Kind.Deer;
        [SerializeField] float homeRadius = 14f;
        [SerializeField] float walkSpeed = 1.1f, fleeSpeed = 7.5f;

        Quadruped rig;
        Vector3 home, target;
        float idleUntil, fleeUntil, calmAt;
        bool grazing;
        float playerSpeed;
        Vector3 lastPlayer;

        public void Configure(Quadruped.Kind k, float radius)
        {
            kind = k;
            homeRadius = radius;
            if (k == Quadruped.Kind.Rabbit)
            {
                walkSpeed = 0.9f;
                fleeSpeed = 6f;
            }
        }

        void Start()
        {
            rig = GetComponent<Quadruped>();
            home = transform.position;
            PickTarget();
            idleUntil = Time.time + Random.Range(1f, 5f);
        }

        void PickTarget()
        {
            var r = Random.insideUnitCircle * homeRadius;
            target = home + new Vector3(r.x, 0f, r.y);
        }

        /// <summary>How close the player may come before it bolts, by how they move.</summary>
        float Wariness(PlayerContext player)
        {
            // Running gets noticed far off; walking (Alt) lets you come close enough to touch.
            float range = playerSpeed > 5f ? 11f : playerSpeed > 2.2f ? 7f : 1.8f;
            if (kind == Quadruped.Kind.Rabbit) range *= 0.8f;
            if (player.Aura != null && player.Aura.ZetsuActive) range = Mathf.Min(range, 1.6f);
            return range;
        }

        void Update()
        {
            var session = GameSession.Instance;
            if (session == null || session.Player == null) return;
            var player = session.Player;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 pp = player.transform.position;
            Vector3 pv = pp - lastPlayer;
            pv.y = 0f;
            playerSpeed = Mathf.Lerp(playerSpeed, pv.magnitude / dt, 1f - Mathf.Exp(-6f * dt));
            lastPlayer = pp;

            Vector3 away = transform.position - pp;
            away.y = 0f;
            float d = away.magnitude;
            bool fleeing = Time.time < fleeUntil;

            if (!fleeing && d < Wariness(player))
            {
                // Spooked: run directly away (a little to the side), then circle back home later.
                fleeUntil = Time.time + Random.Range(2.5f, 4f);
                Vector3 dir = d > 0.01f ? away / d : -transform.forward;
                dir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * dir;
                target = transform.position + dir * fleeSpeed * 4f;
                calmAt = fleeUntil + 4f;
                fleeing = true;
                grazing = false;
                if (kind == Quadruped.Kind.Deer) ImpactEffects.Voice(0.55f); // a snort
            }
            else if (!fleeing && kind == Quadruped.Kind.Deer && d < 2.2f && !session.Progression.HasHeardStory(DeerTouched))
            {
                // Crept all the way up: the deer lets you be.
                session.Progression.MarkStory(DeerTouched);
                session.Progression.NotifyChanged();
                session.PushNotice("You crept right up to the deer. It looks at you, and goes back to grazing.", 4f);
                ImpactEffects.TrainingComplete(transform.position + Vector3.up * 1.2f, 0.5f);
            }

            bool watching = !fleeing && d < Wariness(player) * 2f;
            if (rig != null)
            {
                rig.Alert = watching || fleeing;
                rig.Grazing = grazing && !watching;
            }

            if (!fleeing && Time.time < idleUntil)
            {
                if (watching) Face(pp, dt * 4f);
                return;
            }

            Vector3 to = target - transform.position;
            to.y = 0f;
            float speed = fleeing ? fleeSpeed : walkSpeed;
            if (to.magnitude < 0.4f)
            {
                // Arrived: graze or stand a while, then wander on (back towards home after a scare).
                grazing = Random.value < 0.6f;
                idleUntil = Time.time + Random.Range(3f, 9f);
                PickTarget();
                return;
            }
            if (fleeing) grazing = false;
            Vector3 step = to.normalized * speed * dt;
            Vector3 next = transform.position + step;
            next.y = Ground(next);
            Face(transform.position + to, dt * (fleeing ? 8f : 3f));
            transform.position = next;
            if (!fleeing && Time.time > fleeUntil && Time.time > calmAt - 4f && (transform.position - home).magnitude > homeRadius * 1.5f)
                target = home; // wandered off after a scare: head home
        }

        void Face(Vector3 point, float rate)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to, Vector3.up), Mathf.Clamp01(rate));
        }

        float Ground(Vector3 at)
        {
            // From just above the feet, so a tree trunk it brushes past never lifts it up.
            if (Physics.Raycast(at + Vector3.up * 1f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
                return hit.point.y;
            return transform.position.y;
        }
    }
}
