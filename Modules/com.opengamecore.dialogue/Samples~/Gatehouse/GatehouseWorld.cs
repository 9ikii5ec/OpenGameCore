using UnityEngine;
using UnityEngine.UIElements;

namespace OpenGameCore.Samples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class GatehouseWorld : MonoBehaviour
    {
        private const string PromptVariable = "gate.world.prompt";
        private const string FeedbackVariable = "gate.world.feedback";
        private const string OpenVariable = "gate.world.gate-open";
        private const float Step = 0.6f;

        [SerializeField] private GameContext context;
        [SerializeField] private Transform visitor;
        [SerializeField] private GameObject guard;
        [SerializeField] private GameObject permit;
        [SerializeField] private GameObject gate;
        [SerializeField] private Transform gateLeaf;
        [SerializeField] private GameObject worldObjects;
        [SerializeField] private Camera sceneCamera;

        private VisualElement root;
        private VisualElement screen;
        private VisualElement world;
        private Button use;
        private Label feedback;
        private bool canCollect;
        private Vector3 closedLeafPosition;
        private Rect defaultViewport;
        private float nextPromptRefresh;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            screen = root.Q("gatehouse-screen");
            world = root.Q("gatehouse-world");
            if (world == null)
                return;

            bool available = context != null && visitor != null && worldObjects != null
                && RuleRegistry.Runtime.TryGet("interactions.configure-target", RuleBlockKind.Action, out _);
            world.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            worldObjects?.SetActive(available);
            if (!available)
                return;

            screen.AddToClassList("gatehouse-world-active");
            world.focusable = true;
            world.tabIndex = 0;
            use = world.Q<Button>("world-use");
            feedback = world.Q<Label>("world-feedback");
            canCollect = RuleRegistry.Runtime.TryGet("inventory.give-item", RuleBlockKind.Action, out _);
            closedLeafPosition = gateLeaf.localPosition;
            defaultViewport = sceneCamera.rect;
            sceneCamera.rect = new Rect(0.42f, 0f, 0.58f, 1f);
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            world.RegisterCallback<PointerDownEvent>(FocusWorld);
            use.clicked += Interact;
            world.Focus();
        }

        private void Start()
        {
            if (use == null)
                return;

            context.RaiseSignal("gate.world.prepare-permit", permit);
            context.RaiseSignal("gate.world.prepare-guard", guard);
            context.RaiseSignal("gate.world.prepare-gate", gate);
            RefreshWorld();
        }

        private void OnDisable()
        {
            if (use == null)
                return;

            root.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            world.UnregisterCallback<PointerDownEvent>(FocusWorld);
            use.clicked -= Interact;
            use = null;
            screen.RemoveFromClassList("gatehouse-world-active");
            if (sceneCamera != null)
                sceneCamera.rect = defaultViewport;
        }

        private void Update()
        {
            if (use != null && Time.unscaledTime >= nextPromptRefresh)
                RefreshWorld();
        }

        private void RefreshWorld()
        {
            nextPromptRefresh = Time.unscaledTime + 0.1f;
            bool showPermit = canCollect && GatehouseQuest.CanResolve(context) && !GatehouseHud.HasTravelPermit(context);
            if (permit.activeSelf != showPermit)
                permit.SetActive(showPermit);

            gateLeaf.localPosition = closedLeafPosition + (GateIsOpen() ? Vector3.forward * 2.8f : Vector3.zero);
            context.RaiseSignal("gate.world.read", visitor.gameObject);
            string prompt = ReadText(PromptVariable);
            use.SetEnabled(!string.IsNullOrEmpty(prompt));
            use.text = string.IsNullOrEmpty(prompt) ? "Move closer to interact" : $"{prompt} [E]";
            feedback.text = ReadText(FeedbackVariable);
        }

        private void OnKeyDown(KeyDownEvent input)
        {
            if (input.keyCode == KeyCode.E)
            {
                Interact();
                input.StopPropagation();
                return;
            }

            Vector3 direction = input.keyCode switch
            {
                KeyCode.A or KeyCode.LeftArrow => Vector3.left,
                KeyCode.D or KeyCode.RightArrow => Vector3.right,
                KeyCode.W or KeyCode.UpArrow => Vector3.forward,
                KeyCode.S or KeyCode.DownArrow => Vector3.back,
                _ => Vector3.zero
            };
            if (direction == Vector3.zero)
                return;

            Vector3 position = visitor.position + direction * Step;
            position.x = Mathf.Clamp(position.x, GateIsOpen() ? -4.3f : -2.15f, 13f);
            position.z = Mathf.Clamp(position.z, -3.2f, 3.2f);
            visitor.position = position;
            RefreshWorld();
            input.StopPropagation();
        }

        private void Interact()
        {
            context.RaiseSignal("gate.world.interact", visitor.gameObject);
            RefreshWorld();
        }

        private bool GateIsOpen() =>
            context.Variables.TryGet(OpenVariable, out VariableValue value) && value.Boolean;

        private string ReadText(string key) =>
            context.Variables.TryGet(key, out VariableValue value) ? value.Text : string.Empty;

        private void FocusWorld(PointerDownEvent input)
        {
            if (input.target == world)
                world.Focus();
        }
    }
}
