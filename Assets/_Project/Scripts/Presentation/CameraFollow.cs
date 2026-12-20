using UnityEngine;

namespace StepPlaza.Presentation
{
    // follows the local player, or shows the overview if there isn't one
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Vector3 offset = new(0f, 14f, -11f);
        [SerializeField, Min(0.01f)] private float smoothTime = 0.15f;

        private Transform _target;
        private Vector3 _velocity;
        private Vector3 _overviewPosition;
        private Quaternion _overviewRotation;

        public void Follow(Transform target) => _target = target;

        public void Clear()
        {
            _target = null;
            transform.SetPositionAndRotation(_overviewPosition, _overviewRotation);
        }

        private void Awake()
        {
            _overviewPosition = transform.position;
            _overviewRotation = transform.rotation;
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            var desired = _target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime);
            transform.rotation = Quaternion.LookRotation(_target.position + Vector3.up - transform.position, Vector3.up);
        }
    }
}
