using UnityEngine;

namespace StepPlaza.Presentation
{
    // spin + bob, local only
    public sealed class CoinView : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private float spinDegreesPerSecond = 120f;
        [SerializeField] private float bobHeight = 0.15f;
        [SerializeField] private float bobSpeed = 2.5f;

        private float _phase;

        private void Awake() => _phase = Random.value * Mathf.PI * 2f;

        private void Update()
        {
            var time = Time.time * bobSpeed + _phase;
            visual.localPosition = new Vector3(0f, Mathf.Sin(time) * bobHeight, 0f);
            visual.Rotate(0f, spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
        }
    }
}
