using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Anything the player can use with the Interact key. Registered globally for the interactor and HUD labels.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        [SerializeField] protected string displayName = "Interactable";
        [SerializeField] protected float interactRadius = 2.5f;

        /// <summary>The floating name; an object left with the placeholder name shows its scene name instead.</summary>
        public string DisplayName => displayName == "Interactable" ? gameObject.name : displayName;
        public float InteractRadius => interactRadius;
        public virtual Vector3 Position => transform.position;
        /// <summary>How close you must be to see its floating name (passers-by in the street don't all wear one).</summary>
        public virtual float LabelRange => 30f;

        float labelHeight = -1f;
        /// <summary>
        /// Where its floating name sits above <see cref="Position"/>: just over the top of the thing itself, so the
        /// name never lands on its own sign or awning (a fixed 2.6 m did, on every booth).
        /// </summary>
        public float LabelHeight
        {
            get
            {
                if (labelHeight >= 0f) return labelHeight;
                float top = float.MinValue;
                foreach (var r in GetComponentsInChildren<Renderer>())
                    if (r.enabled && !(r is ParticleSystemRenderer) && r.GetComponent<TextMesh>() == null) top = Mathf.Max(top, r.bounds.max.y);
                // Nothing drawn of its own (its look is a separate model): its solid shape is the next best guide.
                if (top == float.MinValue)
                    foreach (var c in GetComponentsInChildren<Collider>())
                        if (c.enabled && !c.isTrigger) top = Mathf.Max(top, c.bounds.max.y);
                labelHeight = top == float.MinValue ? 2.6f : Mathf.Clamp(top - Position.y + 0.35f, 1.6f, 6f);
                return labelHeight;
            }
        }

        /// <summary>While busy, the interactor keeps routing input here regardless of distance.</summary>
        public virtual bool IsBusy => false;

        public abstract string GetPrompt();
        public abstract void Interact(PlayerContext player);
        public virtual void Adjust(int delta) { }

        protected GameSession Session => GameSession.Instance;
        protected ProgressionService Progression => GameSession.Instance.Progression;

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);
    }
}
