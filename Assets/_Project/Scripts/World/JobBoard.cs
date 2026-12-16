using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// The village's odd-jobs board: take a delivery and run it to someone in town before the time runs out. The time
    /// limit comes from your own running speed, so it stays a sprint as you get faster; the pay grows with the
    /// distance. Early pocket money, a reason to learn the village, and honest legwork.
    /// </summary>
    public class JobBoard : Interactable
    {
        static readonly string[] Parcels = { "a crate of nails", "a sack of rice", "fresh fish on ice", "a letter", "a bundle of rope", "medicine", "a repaired net" };

        Villager target;
        string parcel;
        float timeLeft, limit;
        int pay;
        PlayerContext runner;

        public static JobBoard Active { get; private set; }
        public bool Running => target != null;

        public override string GetPrompt() => Running
            ? $"Delivering {parcel} to {target.DisplayName} — {timeLeft:0}s left   [E] give up"
            : "[E] Odd jobs: take a delivery for Jenny";

        public override void Interact(PlayerContext player)
        {
            if (Running) { Finish(false, "You gave the job up. The board will have more."); return; }
            if (Active != null && Active != this) { Session.PushNotice("Finish the delivery you already took first.", 2f); return; }
            var options = new List<Villager>();
            foreach (var i in All)
                if (i is Villager v && v.LabelRange > 0f && v.isActiveAndEnabled && Vector3.Distance(v.transform.position, transform.position) > 15f)
                    options.Add(v);
            if (options.Count == 0) { Session.PushNotice("No jobs posted today.", 2f); return; }
            target = options[Random.Range(0, options.Count)];
            parcel = Parcels[Random.Range(0, Parcels.Length)];
            runner = player;
            float distance = Vector3.Distance(transform.position, target.transform.position);
            float speed = StatEffects.RunSpeed(Progression.GetAttribute(AttributeId.Speed));
            // Measured on the village: the walking routes are 0.8–1.0x the straight line, so 1.35x plus 6 s is a
            // comfortable run and an easy sprint (the sprint earns the tip).
            limit = timeLeft = distance * 1.35f / speed + 6f;
            pay = Mathf.RoundToInt(40f + distance * 1.6f);
            Active = this;
            Session.PushNotice($"Deliver {parcel} to <b>{target.DisplayName}</b> within {limit:0} seconds. Pay: {pay} Jenny.", 4f);
        }

        void Update()
        {
            if (!Running) return;
            if (target == null || runner == null) { Finish(false, null); return; }
            if (!Session.Paused && !DialogueBox.IsOpen) timeLeft -= Time.deltaTime;
            float d = Vector3.Distance(runner.transform.position, target.transform.position);
            if (d < 2.6f)
            {
                var p = Progression;
                // A fast run earns a tip.
                int tip = timeLeft > limit * 0.35f ? Mathf.RoundToInt(pay * 0.25f) : 0;
                p.State.jenny += pay + tip;
                p.State.deliveriesDone++;
                Encounter.GrantXp(3f + pay / 50f, target.transform.position);
                ImpactEffects.TrainingComplete(target.transform.position, tip > 0 ? 1f : 0.7f);
                Finish(true, $"{target.DisplayName}: \"Right on time, thanks!\" +{pay} Jenny{(tip > 0 ? $" and a {tip} Jenny tip for the speed" : "")}.");
            }
            else if (timeLeft <= 0f)
                Finish(false, $"Too slow: {target.DisplayName} gave up waiting. No pay this time.");
        }

        /// <summary>
        /// Where to run: a marker over the villager's head while they're on screen, or an arrow at the screen's edge
        /// pointing the way when they're not.
        /// </summary>
        void DrawMarker()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 head = target.transform.position + Vector3.up * 2.3f;
            Vector3 sp = cam.WorldToScreenPoint(head);
            float d = Vector3.Distance(runner.transform.position, target.transform.position);
            var gold = new Color(1f, 0.82f, 0.35f);
            bool onScreen = sp.z > 0f && sp.x > 0f && sp.x < Screen.width && sp.y > 0f && sp.y < Screen.height;
            if (onScreen)
            {
                float y = Screen.height - sp.y;
                var r = new Rect(sp.x - 70f, y - 40f, 140f, 36f);
                GUI.Label(r, $"<color=#ffd15a><size=20>▼</size></color>\n<size=11>{target.DisplayName} · {d:0} m</size>", CenteredLabel);
                return;
            }
            // Off screen (or behind): pin an arrow to the edge in the target's direction.
            Vector2 centre = new Vector2(Screen.width, Screen.height) * 0.5f;
            Vector2 dir = new Vector2(sp.x, sp.y) - centre;
            if (sp.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.down;
            dir.Normalize();
            float margin = 46f;
            float scale = Mathf.Min((centre.x - margin) / Mathf.Max(0.001f, Mathf.Abs(dir.x)), (centre.y - margin) / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
            Vector2 edge = centre + dir * scale;
            Vector2 gui = new Vector2(edge.x, Screen.height - edge.y);
            float angle = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, gui);
            GUI.color = gold;
            GUI.Label(new Rect(gui.x - 14f, gui.y - 14f, 28f, 28f), "<size=24>►</size>", CenteredLabel);
            GUI.color = Color.white;
            GUI.matrix = old;
            GUI.Label(new Rect(gui.x - 60f, gui.y + 12f, 120f, 18f), $"<size=11>{d:0} m</size>", CenteredLabel);
        }

        static GUIStyle centered;
        static GUIStyle CenteredLabel => centered ??= new GUIStyle(HudGui.Label) { alignment = TextAnchor.MiddleCenter, richText = true, wordWrap = false };

        void Finish(bool success, string notice)
        {
            if (notice != null) Session?.PushNotice(notice, 4f);
            target = null;
            runner = null;
            if (Active == this) Active = null;
        }

        protected override void OnDisable()
        {
            if (Running) Finish(false, null);
            base.OnDisable();
        }

        void OnGUI()
        {
            if (!Running || Session.InputBlocked || runner == null) return;
            DrawMarker();
            float w = 300f;
            var r = new Rect((Screen.width - w) / 2f, 70f, w, 46f);
            HudGui.Panel(r);
            float d = Vector3.Distance(runner.transform.position, target.transform.position);
            GUI.Label(new Rect(r.x + 10, r.y + 4, w - 20, 18), $"<size=12>Delivery to <b>{target.DisplayName}</b> · {d:0} m</size>", HudGui.Label);
            HudGui.Bar(new Rect(r.x + 10, r.y + 26, w - 20, 12), timeLeft / limit,
                timeLeft > limit * 0.35f ? new Color(0.35f, 0.85f, 0.45f) : new Color(1f, 0.55f, 0.25f), $"{timeLeft:0}s");
        }
    }
}
