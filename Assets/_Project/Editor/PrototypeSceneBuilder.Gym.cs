using UnityEngine;

namespace HunterAwakening.EditorTools
{
    /// <summary>
    /// The training yard as a place rather than a set of stations: a timber gym shed over the Lift Rack, a gate where
    /// the village road arrives, striking dummies, tyres and bleachers along the arena. Positions are yard-local (the
    /// yard root moves everything into place afterwards). Props come from Blender/build_gym.py.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        static void BuildYardDressing()
        {
            var root = new GameObject("Yard Dressing").transform;

            // The gym shed: the Lift Rack (-8, 0, 5) stands inside, the open side faces the spawn.
            var shed = Prop("SM_GymShed", root, new Vector3(-8f, 0f, 4.5f), 0f, 1f, PropCollider.Mesh);
            if (shed != null) WorldSign(shed.transform, "GYM", new Vector3(0f, 3.7f, -2.09f), 0.11f, 0f);

            // The gate where the road from the village climbs into the yard, with a run of fence on each side.
            var gate = Prop("SM_GateArch", root, new Vector3(2f, 0f, -57f), 0f, 1f, PropCollider.None);
            if (gate != null)
            {
                foreach (float x in new[] { -2.3f, 2.3f })
                {
                    var post = new GameObject("Gate Post").AddComponent<BoxCollider>();
                    post.transform.SetParent(gate.transform, false);
                    post.center = new Vector3(x, 1.75f, 0f);
                    post.size = new Vector3(0.4f, 3.5f, 0.4f);
                }
                WorldSign(gate.transform, "TRAINING GROUNDS", new Vector3(0f, 2.62f, -0.07f), 0.055f, 0f);
            }
            for (int i = 0; i < 3; i++)
            {
                float off = 2.3f + 1.5f + i * 3f;
                Prop("SM_FenceSection", root, new Vector3(2f - off - 0.2f * i, 0f, -57f + 0.35f * i), -4f * i, 1f);
                Prop("SM_FenceSection", root, new Vector3(2f + off + 0.2f * i, 0f, -57f + 0.35f * i), 4f * i, 1f);
            }

            // Striking dummies by the arena entrance.
            foreach (var (pos, yaw) in new[]
                     {
                         (new Vector3(13.5f, 0f, -11.5f), 200f), (new Vector3(16f, 0f, -13f), 170f), (new Vector3(11f, 0f, -13.5f), 215f),
                     })
                Prop("SM_TrainingDummy", root, pos, yaw, 1f, PropCollider.Trunk);

            // Tyres and a lifting stone against the shed's left wall.
            Prop("SM_TyreStack", root, new Vector3(-12.6f, 0f, 6.5f), 25f, 1f);

            // Bleachers outside the arena's long walls, facing in (the arena centre is (24, 0, -4)).
            Prop("SM_SpectatorBench", root, new Vector3(22f, 0f, 6.9f), 180f, 1f, PropCollider.Mesh);
            Prop("SM_SpectatorBench", root, new Vector3(27f, 0f, 6.9f), 180f, 1f, PropCollider.Mesh);
            Prop("SM_SpectatorBench", root, new Vector3(24f, 0f, -14.9f), 0f, 1f, PropCollider.Mesh);
        }

        /// <summary>Painted lettering on a prop's sign board (local position; yaw 0 reads from local -Z).</summary>
        static void WorldSign(Transform parent, string text, Vector3 localPosition, float size, float yaw)
        {
            var sign = new GameObject("Sign Text").AddComponent<TextMesh>();
            sign.transform.SetParent(parent, false);
            sign.transform.SetLocalPositionAndRotation(localPosition, Quaternion.Euler(0f, yaw, 0f));
            sign.text = text;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.alignment = TextAlignment.Center;
            sign.characterSize = size;
            sign.fontSize = 48;
            sign.fontStyle = FontStyle.Bold;
            sign.color = new Color(0.22f, 0.14f, 0.08f);
        }
    }
}
