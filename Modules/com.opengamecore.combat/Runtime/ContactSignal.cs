using UnityEngine;

namespace OpenGameCore.Combat
{
    [AddComponentMenu("OpenGameCore/Combat/Contact Signal")]
    public sealed class ContactSignal : MonoBehaviour
    {
        [SerializeField] private GameContext context;
        [SerializeField] private string signalName = "combat.contact";

        private void OnTriggerEnter(Collider other) => Raise(other.attachedRigidbody, other.gameObject);

        private void OnTriggerEnter2D(Collider2D other) => Raise(other.attachedRigidbody, other.gameObject);

        private void Raise(Component body, GameObject colliderObject)
        {
            if (isActiveAndEnabled && context != null)
                context.RaiseSignal(signalName, body != null ? body.gameObject : colliderObject);
        }
    }
}
