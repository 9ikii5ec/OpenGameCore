using UnityEngine;
using UnityEngine.UIElements;

namespace OpenGameCore.Samples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class GatehouseWatchHud : MonoBehaviour
    {
        [SerializeField] private GameContext context;
        [SerializeField] private Transform guard;
        [SerializeField] private Transform visitor;

        private Label status;
        private Button approach;
        private Button charge;
        private Button retreat;
        private SignalBus signals;
        private Vector3 visitorHome;
        private bool nearGuard;
        private bool canCharge;
        private string guardState;

        private void OnEnable()
        {
            VisualElement watch = GetComponent<UIDocument>().rootVisualElement.Q("guard-watch");
            if (watch == null)
                return;

            if (context == null || guard == null || visitor == null
                || !RuleRegistry.Runtime.TryGet("ai.start-patrol", RuleBlockKind.Action, out _))
            {
                watch.style.display = DisplayStyle.None;
                return;
            }

            watch.style.display = DisplayStyle.Flex;
            status = watch.Q<Label>("guard-state");
            approach = watch.Q<Button>("approach-guard");
            charge = watch.Q<Button>("charge-guard");
            retreat = watch.Q<Button>("retreat-from-guard");
            canCharge = RuleRegistry.Runtime.TryGet("combat.apply-damage", RuleBlockKind.Action, out _);
            if (!canCharge)
                charge.text = "Charge (Combat required)";

            visitorHome = visitor.position;
            guardState = "Patrolling";
            signals = context.Signals;
            signals.Raised += ObserveGuard;
            approach.clicked += ApproachGuard;
            charge.clicked += ChargeGuard;
            retreat.clicked += StepAway;
            Refresh();
        }

        private void Start()
        {
            if (signals != null)
                context.RaiseSignal("gate.watch.initialize", guard.gameObject);
        }

        private void OnDisable()
        {
            if (signals == null)
                return;

            signals.Raised -= ObserveGuard;
            signals = null;
            approach.clicked -= ApproachGuard;
            charge.clicked -= ChargeGuard;
            retreat.clicked -= StepAway;
        }

        private void ApproachGuard() => EnterRange("talk");
        private void ChargeGuard() => EnterRange("fight");

        private void EnterRange(string intent)
        {
            if (!GatehouseQuest.CanResolve(context))
                return;

            context.Variables.TrySet("gate.watch.intent", VariableValue.From(intent));
            visitor.position = guard.position;
            nearGuard = true;
            Refresh();
        }

        private void StepAway()
        {
            visitor.position = visitorHome;
            nearGuard = false;
            Refresh();
        }

        private void ObserveGuard(GameSignal signal)
        {
            if (signal.Target != guard.gameObject)
                return;

            string nextState = signal.Name switch
            {
                "ai.detected" => "Alert",
                "ai.lost-target" => "Returning",
                "ai.patrol-resumed" => "Patrolling",
                _ => null
            };
            if (nextState == null)
                return;

            guardState = nextState;
            Refresh();
        }

        private void Refresh()
        {
            status.text = $"Guard: {guardState}";
            retreat.SetEnabled(nearGuard);
            Update();
        }

        private void Update()
        {
            if (signals == null)
                return;

            bool canApproach = !nearGuard && guardState != "Alert" && GatehouseQuest.CanResolve(context);
            if (approach.enabledSelf != canApproach)
                approach.SetEnabled(canApproach);
            if (charge.enabledSelf != (canApproach && canCharge))
                charge.SetEnabled(canApproach && canCharge);
        }
    }
}
