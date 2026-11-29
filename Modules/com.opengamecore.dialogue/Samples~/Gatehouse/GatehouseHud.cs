using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace OpenGameCore.Samples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class GatehouseHud : MonoBehaviour
    {
        [SerializeField] private GameContext context;

        private Label outcome;
        private Label loadStatus;
        private Button loadOutcome;
        private string displayedOutcome;

        private void OnEnable()
        {
            UIDocument document = GetComponent<UIDocument>();
            outcome = document.rootVisualElement.Q<Label>("outcome");
            loadStatus = document.rootVisualElement.Q<Label>("load-status");
            loadOutcome = document.rootVisualElement.Q<Button>("load-outcome");

            bool canLoad = RuleRegistry.Runtime.TryGet("saves.load-slot", RuleBlockKind.Action, out _);
            loadOutcome.SetEnabled(canLoad);
            if (!canLoad)
                loadOutcome.text = "Load last outcome (Saves required)";

            loadOutcome.clicked += LoadLastOutcome;
            displayedOutcome = null;
            Update();
        }

        private void OnDisable()
        {
            if (loadOutcome != null)
                loadOutcome.clicked -= LoadLastOutcome;
        }

        private void Update()
        {
            if (context == null || outcome == null)
                return;

            string value = context.Variables.TryGet("gate.outcome", out VariableValue result) ? result.Text : "Unresolved";
            if (string.Equals(displayedOutcome, value, StringComparison.Ordinal))
                return;

            displayedOutcome = value;
            outcome.text = $"Gate outcome: {value}";
        }

        private void LoadLastOutcome()
        {
            if (context == null)
                return;

            context.Variables.TrySet("gate.loaded", VariableValue.From(false));
            context.RaiseSignal("gate.load");
            bool loaded = context.Variables.TryGet("gate.loaded", out VariableValue result) && result.Boolean;
            loadStatus.text = loaded ? "Last outcome loaded." : "No saved outcome could be loaded.";
        }
    }
}
