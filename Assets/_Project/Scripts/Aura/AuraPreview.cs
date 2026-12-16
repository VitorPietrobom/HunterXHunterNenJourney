using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// A fixed aura source for previews and look tuning: put it next to an <see cref="AuraVisual"/> on any character
    /// and set the look, colour and presence by hand (editor tools render the aura at chosen sizes with it).
    /// </summary>
    public class AuraPreview : MonoBehaviour, IAuraSource
    {
        public AuraLook look = AuraLook.Ren;
        public Color color = new Color(0.4f, 0.8f, 1f);
        [Range(0f, 1f)] public float strength = 1f;
        public float presence = 1f;
        public bool renActive = true;

        public AuraLook Look => look;
        public Color LookColor => color;
        public float LookStrength => strength;
        public float RenPresence => presence;
        public bool RenActive => renActive;
    }
}
