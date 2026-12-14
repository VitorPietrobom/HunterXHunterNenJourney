using UnityEngine;

namespace HunterAwakening
{
    /// <summary>The Hunter Exam registration booth in town: a counter and a sign. Apply here (see <see cref="HunterExam"/>).</summary>
    public class ExamBooth : Interactable
    {
        HunterExam exam;

        public override string GetPrompt()
        {
            if (exam == null) return "";
            if (Progression.HasHeardStory(Quests.Licensed)) return "Hunter Exam registration — you're a licensed Hunter.";
            return exam.CanApply(out var why) ? "[E] Apply for the Hunter Exam (pass or fail, you can always apply again)" : "Hunter Exam registration — " + why;
        }

        public override void Interact(PlayerContext player)
        {
            if (exam != null) exam.Apply(player);
        }

        public static ExamBooth Build(Vector3 at, HunterExam exam)
        {
            var root = new GameObject("Hunter Exam Booth");
            root.transform.position = at;
            var toTown = new Vector3(-at.x, 0f, -at.z);
            if (toTown.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(toTown.normalized);
            var wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.3f, 0.18f) };
            var cloth = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.2f, 0.45f) };
            var sign = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.95f, 0.85f, 0.55f) };
            Block(root.transform, "Counter", new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.8f), wood, true);
            Block(root.transform, "Post L", new Vector3(-1.1f, 1.4f, -0.3f), new Vector3(0.12f, 2.8f, 0.12f), wood, false);
            Block(root.transform, "Post R", new Vector3(1.1f, 1.4f, -0.3f), new Vector3(0.12f, 2.8f, 0.12f), wood, false);
            Block(root.transform, "Awning", new Vector3(0f, 2.85f, 0f), new Vector3(2.6f, 0.08f, 1.3f), cloth, false);
            Block(root.transform, "Sign", new Vector3(0f, 2.35f, 0.32f), new Vector3(1.8f, 0.5f, 0.06f), sign, false);
            var label = new GameObject("Sign Text").AddComponent<TextMesh>();
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.35f, 0.36f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            label.text = "HUNTER EXAM";
            label.anchor = TextAnchor.MiddleCenter;
            label.characterSize = 0.07f;
            label.fontSize = 48;
            label.color = new Color(0.12f, 0.1f, 0.08f);
            var booth = root.AddComponent<ExamBooth>();
            booth.exam = exam;
            return booth;
        }

        static void Block(Transform parent, string name, Vector3 local, Vector3 scale, Material material, bool solid)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!solid) Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
