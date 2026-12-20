using System;
using System.Collections.Generic;
using StepPlaza.Core;
using StepPlaza.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace StepPlaza.Presentation.UI
{
    // name tags that follow each avatar
    public sealed class NameplateLayer : MonoBehaviour
    {
        private static readonly Vector3 HeadOffset = new(0f, 2.4f, 0f);

        // the champion's crown sticks up above the head, keep the name tag clear of it
        private static readonly Vector3 CrownedHeadOffset = new(0f, 3.15f, 0f);

        private readonly Dictionary<PlayerAvatar, Plate> _plates = new();
        private VisualElement _layer;
        private Camera _camera;
        private GameConfig _config;

        public void Initialize(VisualElement layer, Camera worldCamera, GameConfig config)
        {
            _layer = layer;
            _camera = worldCamera;
            _config = config;
        }

        private void OnEnable()
        {
            PlayerAvatar.AnySpawned += Add;
            PlayerAvatar.AnyDespawned += Remove;
        }

        private void OnDisable()
        {
            PlayerAvatar.AnySpawned -= Add;
            PlayerAvatar.AnyDespawned -= Remove;
            foreach (var avatar in new List<PlayerAvatar>(_plates.Keys))
            {
                Remove(avatar);
            }
        }

        private void Add(PlayerAvatar avatar)
        {
            if (_layer == null || _plates.ContainsKey(avatar))
            {
                return;
            }

            var label = new Label();
            label.AddToClassList("nameplate");
            label.EnableInClassList("nameplate--local", avatar.IsOwner);
            _layer.Add(label);

            var plate = new Plate(label, identity => Refresh(label, identity));
            _plates.Add(avatar, plate);
            avatar.IdentityChanged += plate.OnIdentityChanged;
            Refresh(label, avatar.Identity);
        }

        private void Remove(PlayerAvatar avatar)
        {
            if (!_plates.Remove(avatar, out var plate))
            {
                return;
            }

            avatar.IdentityChanged -= plate.OnIdentityChanged;
            plate.Label.RemoveFromHierarchy();
        }

        private void Refresh(Label label, AvatarIdentity identity)
        {
            label.text = !identity.IsAssigned ? "…"
                : identity.IsChampion ? $"{identity.DisplayName} · Champion"
                : identity.DisplayName.ToString();
            label.EnableInClassList("nameplate--champion", identity.IsChampion);
            label.style.borderBottomColor = _config.GetPlayerColor(identity.ColorIndex);
        }

        private void LateUpdate()
        {
            if (_camera == null || _layer?.panel == null)
            {
                return;
            }

            foreach (var (avatar, plate) in _plates)
            {
                var world = avatar.transform.position + (avatar.Identity.IsChampion ? CrownedHeadOffset : HeadOffset);
                var inFront = Vector3.Dot(world - _camera.transform.position, _camera.transform.forward) > 0f;
                plate.Label.visible = inFront;
                if (!inFront)
                {
                    continue;
                }

                var panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(_layer.panel, world, _camera);
                plate.Label.style.left = panelPoint.x;
                plate.Label.style.top = panelPoint.y;
            }
        }

        private sealed class Plate
        {
            public Plate(Label label, Action<AvatarIdentity> onIdentityChanged)
            {
                Label = label;
                OnIdentityChanged = onIdentityChanged;
            }

            public Label Label { get; }
            public Action<AvatarIdentity> OnIdentityChanged { get; }
        }
    }
}
