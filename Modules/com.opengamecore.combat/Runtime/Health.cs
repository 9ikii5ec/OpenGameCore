using System;
using UnityEngine;
using UnityEngine.Events;

namespace OpenGameCore.Combat
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OpenGameCore/Combat/Health")]
    public sealed class Health : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private UnityEvent<int> healthChanged = new();

        private RuleRegistry session;
        private int current;

        public int MaxHealth => Math.Max(1, maxHealth);

        public int CurrentHealth
        {
            get
            {
                EnsureSession();
                return current;
            }
        }

        public bool ApplyDamage(int amount)
        {
            EnsureSession();
            if (amount <= 0 || current == 0)
                return false;

            current -= Math.Min(current, amount);
            healthChanged.Invoke(current);
            return true;
        }

        private void EnsureSession()
        {
            if (session == RuleRegistry.Runtime)
                return;

            session = RuleRegistry.Runtime;
            current = MaxHealth;
        }
    }
}
