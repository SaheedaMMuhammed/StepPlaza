using StepPlaza.Core;
using Unity.Netcode;
using UnityEngine;

namespace StepPlaza.Networking
{
    // Runs on the owner. NetworkTransform (owner authority) syncs it to everyone else.
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : NetworkBehaviour
    {
        private const float Gravity = -20f;
        private const float GroundedVerticalSpeed = -2f;

        [SerializeField] private GameConfig config;
        [SerializeField] private CharacterController controller;

        private IPlayerInput _input;
        private float _verticalSpeed;

        public void Bind(IPlayerInput input) => _input = input;

        public void Unbind() => _input = null;

        public override void OnNetworkDespawn() => Unbind();

        private void Update()
        {
            if (!IsSpawned || !IsOwner || _input == null)
            {
                return;
            }

            var move = Vector2.ClampMagnitude(_input.Move, 1f);
            var direction = new Vector3(move.x, 0f, move.y);

            _verticalSpeed = controller.isGrounded ? GroundedVerticalSpeed : _verticalSpeed + Gravity * Time.deltaTime;
            var velocity = direction * config.MoveSpeed + Vector3.up * _verticalSpeed;
            controller.Move(velocity * Time.deltaTime);

            if (direction.sqrMagnitude > 0.0001f)
            {
                var target = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, config.TurnSpeedDegrees * Time.deltaTime);
            }
        }

        private void Reset() => controller = GetComponent<CharacterController>();
    }
}
