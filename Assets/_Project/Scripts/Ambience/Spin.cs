using UnityEngine;

namespace HunterAwakening
{
    /// <summary>Turns steadily about a local axis: a windmill's sails, a lighthouse's lamp.</summary>
    public class Spin : MonoBehaviour
    {
        [SerializeField] Vector3 axis = Vector3.forward;
        [SerializeField] float degreesPerSecond = 30f;

        public void Configure(Vector3 localAxis, float speed)
        {
            axis = localAxis;
            degreesPerSecond = speed;
        }

        void Update() => transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
