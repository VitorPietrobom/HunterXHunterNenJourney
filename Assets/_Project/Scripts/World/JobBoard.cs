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
            // The straight line is shorter than the streets: allow for that, but keep it a run.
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
