using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Interactions
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OpenGameCore/Interactions/Interactable")]
    public sealed class Interactable : MonoBehaviour
    {
        private static readonly HashSet<Interactable> EnabledTargets = new();

        [SerializeField] private GameContext context;
        [SerializeField] private string signalName;
        [SerializeField] private string prompt = "Interact";
        [SerializeField, Min(0.01f)] private float radius = 1.5f;

        public string Prompt => prompt;

        private void OnEnable() => EnabledTargets.Add(this);
        private void OnDisable() => EnabledTargets.Remove(this);

        internal void Configure(GameContext game, string signal, string text, float range)
        {
            context = game;
            signalName = signal;
            prompt = text;
            radius = range;
        }

        public bool TryInteract(Transform interactor)
        {
            if (interactor == null || !TryMeasure(context, interactor.position, out _))
                return false;

            return context.Signals.Publish(new GameSignal(signalName, gameObject));
        }

        public static Interactable FindNearest(GameContext game, Vector3 position)
        {
            Interactable nearest = null;
            float bestDistance = float.PositiveInfinity;
            foreach (Interactable target in EnabledTargets)
            {
                if (target == null || !target.TryMeasure(game, position, out float distance))
                    continue;

                if (distance < bestDistance || (distance == bestDistance && nearest != null
                    && target.GetInstanceID() < nearest.GetInstanceID()))
                {
                    bestDistance = distance;
                    nearest = target;
                }
            }

            return nearest;
        }

        private bool TryMeasure(GameContext game, Vector3 position, out float distance)
        {
            distance = (transform.position - position).sqrMagnitude;
            return isActiveAndEnabled && game != null && context == game && !string.IsNullOrWhiteSpace(signalName)
                && radius > 0f && distance <= radius * radius;
        }
    }
}
