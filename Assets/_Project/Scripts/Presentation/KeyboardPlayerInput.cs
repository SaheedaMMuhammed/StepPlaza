using System;
using StepPlaza.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StepPlaza.Presentation
{
    // Keyboard + gamepad bindings set up in code. The on-screen step button goes through here too.
    public sealed class KeyboardPlayerInput : IPlayerInput, IDisposable
    {
        private readonly InputAction _move;
        private readonly InputAction _simulatedStep;
        private readonly InputAction _skipDay;

        public KeyboardPlayerInput()
        {
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _simulatedStep = new InputAction("SimulatedStep", InputActionType.Button);
            _simulatedStep.AddBinding("<Keyboard>/space");
            _simulatedStep.AddBinding("<Gamepad>/buttonSouth");
            _simulatedStep.performed += HandleSimulatedStep;

            // demo time skip, the server ignores it unless started with -devtools
            _skipDay = new InputAction("SkipDay", InputActionType.Button);
            _skipDay.AddBinding("<Keyboard>/f9");
            _skipDay.performed += HandleSkipDay;

            _move.Enable();
            _simulatedStep.Enable();
            _skipDay.Enable();
        }

        public event Action SimulatedStepRequested;

        public event Action SkipDayRequested;

        public Vector2 Move => Application.isFocused ? _move.ReadValue<Vector2>() : Vector2.zero;

        // on-screen button
        public void RequestSimulatedStep() => SimulatedStepRequested?.Invoke();

        public void Dispose()
        {
            _simulatedStep.performed -= HandleSimulatedStep;
            _skipDay.performed -= HandleSkipDay;
            _move.Dispose();
            _simulatedStep.Dispose();
            _skipDay.Dispose();
        }

        private void HandleSimulatedStep(InputAction.CallbackContext _)
        {
            if (Application.isFocused)
            {
                SimulatedStepRequested?.Invoke();
            }
        }

        private void HandleSkipDay(InputAction.CallbackContext _)
        {
            if (Application.isFocused)
            {
                SkipDayRequested?.Invoke();
            }
        }
    }
}
