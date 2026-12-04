using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Combat
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OpenGameCore/Combat/Melee Attack 2D")]
    public sealed class MeleeAttack2D : MonoBehaviour
    {
        [SerializeField] private GameContext context;
        [SerializeField] private Transform origin;
        [SerializeField] private string signalName = "combat.attack-hit";
        [SerializeField] private LayerMask targetLayers = ~0;
        [SerializeField, Min(0f)] private float reach = 0.75f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.48f;
        [SerializeField, Min(0f)] private float cooldown = 0.35f;

        private readonly List<Collider2D> hits = new(8);
        private RuleRegistry session;
        private double nextAttackTime;
        private Vector2 aim = Vector2.right;

        internal bool IsConfigured => context != null && !string.IsNullOrWhiteSpace(signalName);

        public void SetAim(Vector2 direction)
        {
            if (!float.IsFinite(direction.x) || !float.IsFinite(direction.y))
                return;

            float largest = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            if (largest > 0f)
                aim = (direction / largest).normalized;
        }

        public void Attack() => TryAttack(aim);

        public bool TryAttack(Vector2 direction)
        {
            if (!isActiveAndEnabled || !IsConfigured)
                return false;

            SetAim(direction);
            if (session != RuleRegistry.Runtime)
            {
                session = RuleRegistry.Runtime;
                nextAttackTime = 0d;
            }

            double now = Time.timeAsDouble;
            if (now < nextAttackTime)
                return false;

            nextAttackTime = now + Mathf.Max(0f, cooldown);
            Vector2 point = (Vector2)(origin != null ? origin.position : transform.position) + aim * Mathf.Max(0f, reach);
            Health target = FindTarget(point);
            if (target != null)
                context.RaiseSignal(signalName, target.gameObject);

            return true;
        }

        private Health FindTarget(Vector2 point)
        {
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(targetLayers);
            gameObject.scene.GetPhysicsScene2D().OverlapCircle(point, Mathf.Max(0.01f, hitRadius), filter, hits);

            Health closest = null;
            float closestDistance = float.PositiveInfinity;
            foreach (Collider2D hit in hits)
            {
                if (hit == null)
                    continue;

                var health = hit.GetComponentInParent<Health>();
                if (health == null || health.transform.IsChildOf(transform) || transform.IsChildOf(health.transform)
                    || !health.isActiveAndEnabled || health.CurrentHealth <= 0)
                    continue;

                float distance = (hit.ClosestPoint(point) - point).sqrMagnitude;
                if (distance < closestDistance || (distance == closestDistance && closest != null
                    && health.GetInstanceID() < closest.GetInstanceID()))
                {
                    closest = health;
                    closestDistance = distance;
                }
            }

            hits.Clear();
            return closest;
        }
    }
}
