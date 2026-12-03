using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace OpenGameCore.Samples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class GatehouseHud : MonoBehaviour
    {
        private static readonly RuleBlock[] HasPermit =
        {
            new RuleBlock("inventory.has-item", VariableValue.From("gatehouse.travel-permit"), VariableValue.From(1))
        };

        [SerializeField] private GameContext context;

        private Label outcome;
        private Label loadStatus;
        private Label questProgress;
        private Button loadOutcome;
        private Button findPermit;
        private bool inventoryAvailable;
        private string displayedOutcome;

        private void OnEnable()
        {
            UIDocument document = GetComponent<UIDocument>();
            outcome = document.rootVisualElement.Q<Label>("outcome");
            loadStatus = document.rootVisualElement.Q<Label>("load-status");
            loadOutcome = document.rootVisualElement.Q<Button>("load-outcome");
            findPermit = document.rootVisualElement.Q<Button>("find-permit");
            VisualElement quest = document.rootVisualElement.Q("gatehouse-quest");
            if (quest != null)
            {
                bool showQuest = GatehouseQuest.IsInstalled;
                quest.style.display = showQuest ? DisplayStyle.Flex : DisplayStyle.None;
                questProgress = showQuest ? quest.Q<Label>("gatehouse-quest-progress") : null;
            }

            bool canLoad = RuleRegistry.Runtime.TryGet("saves.load-slot", RuleBlockKind.Action, out _);
            loadOutcome.SetEnabled(canLoad);
            if (!canLoad)
                loadOutcome.text = "Load saved state (Saves required)";

            inventoryAvailable = RuleRegistry.Runtime.TryGet("inventory.give-item", RuleBlockKind.Action, out _);
            if (findPermit != null)
            {
                findPermit.style.display = inventoryAvailable ? DisplayStyle.Flex : DisplayStyle.None;
                findPermit.clicked += FindPermit;
            }

            loadOutcome.clicked += LoadLastOutcome;
            displayedOutcome = null;
            Update();
        }

        private void Start()
        {
            if (context != null)
                context.RaiseSignal("gate.initialize");
        }

        private void OnDisable()
        {
            if (loadOutcome != null)
                loadOutcome.clicked -= LoadLastOutcome;
            if (findPermit != null)
                findPermit.clicked -= FindPermit;
        }

        private void Update()
        {
            if (context == null || outcome == null)
                return;

            if (questProgress != null)
            {
                string progress = GatehouseQuest.Describe(context);
                if (!string.Equals(questProgress.text, progress, StringComparison.Ordinal))
                    questProgress.text = progress;
            }

            if (inventoryAvailable && findPermit != null)
            {
                bool hasPermit = HasTravelPermit(context);
                bool canFind = !hasPermit && GatehouseQuest.CanResolve(context);
                if (findPermit.enabledSelf != canFind)
                    findPermit.SetEnabled(canFind);
                string permitLabel = hasPermit ? "Travel permit found" : "Search for the travel permit";
                if (!string.Equals(findPermit.text, permitLabel, StringComparison.Ordinal))
                    findPermit.text = permitLabel;
            }

            string value = context.Variables.TryGet("gate.outcome", out VariableValue result) ? result.Text : "Unresolved";
            if (string.Equals(displayedOutcome, value, StringComparison.Ordinal))
                return;

            displayedOutcome = value;
            outcome.text = $"Gate outcome: {value}";
        }

        private void FindPermit()
        {
            if (GatehouseQuest.CanResolve(context) && !HasTravelPermit(context))
                context.RaiseSignal("gate.find-permit");
        }

        internal static bool HasTravelPermit(GameContext context) =>
            RuleEngine.EvaluateConditions(HasPermit, context.CreateRuleContext(context.gameObject),
                RuleRegistry.Runtime) == RuleResult.Succeeded;

        private void LoadLastOutcome()
        {
            if (context == null)
                return;

            context.Variables.TrySet("gate.loaded", VariableValue.From(false));
            context.RaiseSignal("gate.load");
            bool loaded = context.Variables.TryGet("gate.loaded", out VariableValue result) && result.Boolean;
            loadStatus.text = loaded ? "Saved state loaded." : "No saved state could be loaded.";
        }
    }
}
