using System;
using UnityEngine;

namespace StepPlaza.Core
{
    // so gameplay code doesn't care which device the input comes from
    public interface IPlayerInput
    {
        // x = right, y = forward, length 0..1
        Vector2 Move { get; }

        event Action SimulatedStepRequested;
    }
}
