using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine;

namespace StepPlaza.Presentation
{
    // Colour tint + procedural walk (bob, lean, feet) based on how fast the avatar moves.
    // Only reads the synced transform, so remote players animate too.
    // Also puts a gold crown on the weekly champion.
    public sealed class AvatarView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly Color CrownGold = new(1f, 0.78f, 0.2f);

        [SerializeField] private PlayerAvatar avatar;
        [SerializeField] private GameConfig config;
        [SerializeField] private Renderer[] tintedRenderers;

        [Header("Walk animation")]
        [SerializeField] private Transform visual;
        [SerializeField] private Transform leftFoot;
        [SerializeField] private Transform rightFoot;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float leanDegrees = 9f;
        [SerializeField] private float footSwing = 0.22f;
        [SerializeField] private float footLift = 0.12f;

        private MaterialPropertyBlock _block;
        private Vector3 _lastPosition;
        private float _speed;
        private float _phase;
        private Vector3 _leftFootRest;
        private Vector3 _rightFootRest;
        private GameObject _crown;
        private Material _crownMaterial;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _leftFootRest = leftFoot.localPosition;
            _rightFootRest = rightFoot.localPosition;
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            avatar.IdentityChanged += Apply;
            Apply(avatar.Identity);
        }

        private void OnDisable() => avatar.IdentityChanged -= Apply;

        private void OnDestroy()
        {
            if (_crownMaterial != null)
            {
                Destroy(_crownMaterial);
            }
        }

        private void LateUpdate()
        {
            var delta = transform.position - _lastPosition;
            delta.y = 0f;
            _lastPosition = transform.position;

            var dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var instantSpeed = delta.magnitude / dt;
            _speed = Mathf.Lerp(_speed, instantSpeed, 1f - Mathf.Exp(-12f * dt));

            // one stride = 2 steps, matches the step counter
            var stride = config.StepLengthMeters * 2f;
            _phase = (_phase + delta.magnitude / stride * Mathf.PI * 2f) % (Mathf.PI * 2f);

            var moving = Mathf.Clamp01(_speed / config.MoveSpeed);
            var bob = Mathf.Abs(Mathf.Sin(_phase)) * bobHeight * moving;
            var breathe = Mathf.Sin(Time.time * 2.2f) * 0.015f * (1f - moving);

            visual.localPosition = new Vector3(0f, bob, 0f);
            visual.localRotation = Quaternion.Euler(leanDegrees * moving, 0f, Mathf.Sin(_phase) * 3f * moving);
            visual.localScale = new Vector3(1f - breathe, 1f + breathe, 1f - breathe);

            var swing = Mathf.Sin(_phase) * footSwing * moving;
            leftFoot.localPosition = _leftFootRest + new Vector3(0f, Mathf.Max(0f, Mathf.Cos(_phase)) * footLift * moving, swing);
            rightFoot.localPosition = _rightFootRest + new Vector3(0f, Mathf.Max(0f, -Mathf.Cos(_phase)) * footLift * moving, -swing);

            if (_crown != null && _crown.activeSelf)
            {
                _crown.transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.Self);
            }
        }

        private void Apply(AvatarIdentity identity)
        {
            var color = identity.IsAssigned ? config.GetPlayerColor(identity.ColorIndex) : Color.gray;
            foreach (var target in tintedRenderers)
            {
                target.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                target.SetPropertyBlock(_block);
            }

            SetCrown(identity.IsAssigned && identity.IsChampion);
        }

        private void SetCrown(bool show)
        {
            if (show && _crown == null)
            {
                _crown = BuildCrown();
            }

            if (_crown != null)
            {
                _crown.SetActive(show);
            }
        }

        // simple crown out of primitives: a band with five points on top
        private GameObject BuildCrown()
        {
            var crown = new GameObject("Crown");
            crown.transform.SetParent(visual, false);

            var radius = 0.25f;
            var top = 1.9f;
            if (tintedRenderers.Length > 0 && tintedRenderers[0] != null)
            {
                var bounds = tintedRenderers[0].bounds;
                top = visual.InverseTransformPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z)).y;
                radius = Mathf.Clamp(bounds.extents.x * 0.55f, 0.18f, 0.35f);
                _crownMaterial = new Material(tintedRenderers[0].sharedMaterial) { name = "Crown (runtime)" };
                _crownMaterial.SetColor(BaseColorId, CrownGold);
                _crownMaterial.SetFloat(MetallicId, 0.8f);
                _crownMaterial.SetFloat(SmoothnessId, 0.75f);
            }

            crown.transform.localPosition = new Vector3(0f, top - 0.05f, 0f);

            var band = Part(PrimitiveType.Cylinder, crown.transform);
            band.localScale = new Vector3(radius * 2f, 0.07f, radius * 2f);
            band.localPosition = new Vector3(0f, 0.07f, 0f);

            for (var i = 0; i < 5; i++)
            {
                var angle = i * Mathf.PI * 2f / 5f;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * 0.85f);

                var point = Part(PrimitiveType.Cube, crown.transform);
                point.localScale = new Vector3(0.09f, 0.18f, 0.09f);
                point.localPosition = offset + new Vector3(0f, 0.22f, 0f);
                point.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 45f);

                var gem = Part(PrimitiveType.Sphere, crown.transform);
                gem.localScale = Vector3.one * 0.07f;
                gem.localPosition = offset + new Vector3(0f, 0.33f, 0f);
            }

            return crown;
        }

        private Transform Part(PrimitiveType type, Transform parent)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = type.ToString();
            DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);

            var renderer = part.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (_crownMaterial != null)
            {
                renderer.sharedMaterial = _crownMaterial;
            }

            return part.transform;
        }
    }
}
