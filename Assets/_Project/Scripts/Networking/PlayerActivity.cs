using StepPlaza.Core;
using Unity.Netcode;
using UnityEngine;

namespace StepPlaza.Networking
{
    // Server: measures how far the avatar walked and reports the steps.
    // Owner: sends step button presses to the server. Only the server changes the counts.
    public sealed class PlayerActivity : NetworkBehaviour
    {
        [SerializeField] private GameConfig config;

        private IPlayerInput _input;

        // server only
        private string _playerId;
        private IPlayerActivitySink _sink;
        private StepCounter _stepCounter;
        private float _nextSampleTime;
        private float _nextSimulatedStepTime;

        public void ServerBegin(string playerId, IPlayerActivitySink sink)
        {
            _playerId = playerId;
            _sink = sink;
            _stepCounter = new StepCounter(config.StepLengthMeters, config.MaxCreditedSpeed);
            _stepCounter.Sample(transform.position, Time.time);
            _nextSampleTime = Time.time + config.StepSampleIntervalSeconds;
        }

        public void BindInput(IPlayerInput input)
        {
            UnbindInput();
            _input = input;
            _input.SimulatedStepRequested += HandleSimulatedStepRequested;
        }

        public void UnbindInput()
        {
            if (_input != null)
            {
                _input.SimulatedStepRequested -= HandleSimulatedStepRequested;
                _input = null;
            }
        }

        public override void OnNetworkDespawn()
        {
            UnbindInput();
            if (IsServer && _sink != null)
            {
                _sink.ReportPosition(_playerId, transform.position);
            }

            _sink = null;
        }

        private void Update()
        {
            if (_sink == null || Time.time < _nextSampleTime)
            {
                return;
            }

            _nextSampleTime = Time.time + config.StepSampleIntervalSeconds;
            var position = transform.position;
            var steps = _stepCounter.Sample(position, Time.time);

            _sink.ReportPosition(_playerId, position);
            if (steps > 0)
            {
                _sink.ReportWalkedSteps(_playerId, steps);
            }
        }

        private void HandleSimulatedStepRequested()
        {
            if (IsSpawned && IsOwner)
            {
                RequestSimulatedStepRpc();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestSimulatedStepRpc()
        {
            // cooldown so a hacked client can't spam steps
            if (_sink == null || Time.time < _nextSimulatedStepTime)
            {
                return;
            }

            _nextSimulatedStepTime = Time.time + config.SimulatedStepCooldownSeconds;
            _sink.ReportSimulatedStep(_playerId);
        }
    }
}
