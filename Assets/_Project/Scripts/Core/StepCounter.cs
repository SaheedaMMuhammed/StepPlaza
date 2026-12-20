using System;
using UnityEngine;

namespace StepPlaza.Core
{
    // Distance walked -> steps.
    // Distance is paid out of a budget that refills at MaxSpeed and can hold BurstSeconds worth.
    // That way jitter / catch-up after a lag spike still counts, but on average you can't
    // earn steps faster than walking (teleporting or speed hacks get almost nothing).
    public sealed class StepCounter
    {
        public const float BurstSeconds = 2f;

        private readonly float _stepLength;
        private float _carriedDistance;
        private float _budget;
        private Vector3? _lastPosition;
        private float _lastTime;

        public StepCounter(float stepLength, float maxSpeed)
        {
            if (stepLength <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(stepLength), "Step length must be positive.");
            }

            if (maxSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(maxSpeed), "Max speed must be positive.");
            }

            _stepLength = stepLength;
            MaxSpeed = maxSpeed;
        }

        public float MaxSpeed { get; }

        // returns the number of new whole steps
        public int Sample(Vector3 position, float time)
        {
            if (_lastPosition is not { } last)
            {
                _lastPosition = position;
                _lastTime = time;
                return 0;
            }

            var elapsed = Mathf.Max(0f, time - _lastTime);
            _budget = Mathf.Min(_budget + MaxSpeed * elapsed, MaxSpeed * BurstSeconds);
            _lastTime = time;
            _lastPosition = position;

            var delta = position - last;
            delta.y = 0f;
            var credited = Mathf.Min(delta.magnitude, _budget);
            _budget -= credited;
            _carriedDistance += credited;

            var steps = (int)(_carriedDistance / _stepLength);
            _carriedDistance -= steps * _stepLength;
            return steps;
        }

        // call after a respawn
        public void Reset()
        {
            _lastPosition = null;
            _carriedDistance = 0f;
            _budget = 0f;
        }
    }
}
