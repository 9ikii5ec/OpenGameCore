using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace OpenGameCore.Input
{
    [AddComponentMenu("OpenGameCore/Input/Input Button Relay")]
    public sealed class InputButtonRelay : MonoBehaviour
    {
        [SerializeField] private UnityEvent performed = new();
        [SerializeField] private GameContext context;
        [SerializeField] private string signalName;
        [SerializeField, Tooltip("The signal targets this GameObject when no target is assigned.")]
        private GameObject signalTarget;

        public void ReadInput(InputAction.CallbackContext input)
        {
            if (!isActiveAndEnabled || !input.performed || input.action.type != InputActionType.Button)
                return;

            performed.Invoke();
            if (context != null && !string.IsNullOrWhiteSpace(signalName))
                context.RaiseSignal(signalName, signalTarget != null ? signalTarget : gameObject);
        }
    }
}
