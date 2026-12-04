using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace OpenGameCore.Input
{
    [AddComponentMenu("OpenGameCore/Input/Input Vector2 Relay")]
    public sealed class InputVector2Relay : MonoBehaviour
    {
        [SerializeField, Tooltip("Receives the Vector2 value. Cancellation sends zero.")]
        private UnityEvent<Vector2> valueChanged = new();

        private Vector2 currentValue;

        public void ReadInput(InputAction.CallbackContext input)
        {
            if (!isActiveAndEnabled)
                return;

            if (input.canceled)
                SetValue(Vector2.zero);
            else if (input.performed && input.valueType == typeof(Vector2))
                SetValue(input.ReadValue<Vector2>());
        }

        private void OnDisable() => SetValue(Vector2.zero);

        private void SetValue(Vector2 value)
        {
            if (currentValue.Equals(value))
                return;

            currentValue = value;
            valueChanged.Invoke(value);
        }
    }
}
