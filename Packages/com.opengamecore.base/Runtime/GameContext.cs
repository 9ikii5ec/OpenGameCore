using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore
{
    public readonly struct GameSignal
    {
        public string Name { get; }
        public GameObject Target { get; }

        public GameSignal(string name, GameObject target = null)
        {
            Name = name;
            Target = target;
        }
    }

    public sealed class SignalBus
    {
        private readonly HashSet<string> activeSignals = new(StringComparer.Ordinal);

        public event Action<GameSignal> Raised;

        public bool Publish(GameSignal signal)
        {
            if (string.IsNullOrWhiteSpace(signal.Name) || !activeSignals.Add(signal.Name))
                return false;

            try
            {
                Raised?.Invoke(signal);
                return true;
            }
            finally
            {
                activeSignals.Remove(signal.Name);
            }
        }
    }

    [AddComponentMenu("OpenGameCore/Game Context")]
    public sealed class GameContext : MonoBehaviour
    {
        [SerializeField] private List<VariableEntry> initialVariables = new();

        private RuleRegistry session;
        private GlobalVariables variables;
        private SignalBus signals;

        public GlobalVariables Variables
        {
            get
            {
                EnsureSession();
                return variables;
            }
        }

        public SignalBus Signals
        {
            get
            {
                EnsureSession();
                return signals;
            }
        }

        public void RaiseSignal(string signalName) => Signals.Publish(new GameSignal(signalName));

        public void RaiseSignal(string signalName, GameObject target) =>
            Signals.Publish(new GameSignal(signalName, target));

        public RuleContext CreateRuleContext(GameObject target) => new(Variables, target, this);

        private void EnsureSession()
        {
            if (session == RuleRegistry.Runtime)
                return;

            session = RuleRegistry.Runtime;
            variables = new GlobalVariables(initialVariables);
            signals = new SignalBus();
        }
    }
}
