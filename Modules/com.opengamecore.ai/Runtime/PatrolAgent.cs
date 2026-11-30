using UnityEngine;

namespace OpenGameCore.AI
{
    public enum PatrolState
    {
        Patrolling,
        Alert,
        Returning
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("OpenGameCore/AI/Patrol Agent")]
    public sealed class PatrolAgent : MonoBehaviour
    {
        public const string DetectedSignal = "ai.detected";
        public const string LostTargetSignal = "ai.lost-target";
        public const string PatrolResumedSignal = "ai.patrol-resumed";

        [SerializeField] private GameContext context;
        [SerializeField] private Transform target;
        [SerializeField, Tooltip("World-space offsets from the agent's starting position.")]
        private Vector3[] waypoints = { Vector3.zero, new Vector3(4f, 0f, 0f) };
        [SerializeField, Min(0f)] private float speed = 2f;
        [SerializeField, Min(0f)] private float detectionRange = 1.5f;
        [SerializeField, Min(0f)] private float alertRange = 2f;
        [SerializeField, Min(0f)] private float alertDelay = 1f;

        private RuleRegistry session;
        private PatrolState state;
        private Vector3 origin;
        private int waypoint;
        private float unseenTime;

        public PatrolState State
        {
            get
            {
                EnsureSession();
                return state;
            }
        }

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void OnEnable() => EnsureSession();

        private void Update()
        {
            EnsureSession();

            if (state == PatrolState.Alert)
            {
                UpdateAlert(Time.deltaTime);
                return;
            }

            if (IsTargetInRange(detectionRange))
            {
                unseenTime = 0f;
                Transition(PatrolState.Alert, DetectedSignal);
                return;
            }

            if (!MoveToWaypoint(Time.deltaTime))
                return;

            if (waypoints != null && waypoints.Length > 0)
                waypoint = (waypoint + 1) % waypoints.Length;
            if (state == PatrolState.Returning)
                Transition(PatrolState.Patrolling, PatrolResumedSignal);
        }

        internal void ConfigureLine(GameContext game, Transform detectionTarget, float distance, float moveSpeed,
            float range, float delay)
        {
            context = game;
            target = detectionTarget;
            waypoints = new[] { Vector3.zero, Vector3.right * distance };
            speed = moveSpeed;
            detectionRange = range;
            alertRange = range <= float.MaxValue / 1.25f ? range * 1.25f : float.MaxValue;
            alertDelay = delay;
            ResetPatrol();
        }

        private void UpdateAlert(float deltaTime)
        {
            if (IsTargetInRange(Mathf.Max(detectionRange, alertRange)))
            {
                unseenTime = 0f;
                return;
            }

            unseenTime += deltaTime;
            if (unseenTime >= Mathf.Max(0f, alertDelay))
                Transition(PatrolState.Returning, LostTargetSignal);
        }

        private bool IsTargetInRange(float range) =>
            target != null && Vector3.Distance(transform.position, target.position) <= Mathf.Max(0f, range);

        private bool MoveToWaypoint(float deltaTime)
        {
            Vector3 destination = waypoints == null || waypoints.Length == 0 ? origin : origin + waypoints[waypoint];
            transform.position = Vector3.MoveTowards(transform.position, destination, Mathf.Max(0f, speed) * deltaTime);
            return transform.position == destination;
        }

        private void Transition(PatrolState nextState, string signal)
        {
            state = nextState;
            if (context != null)
                context.RaiseSignal(signal, gameObject);
        }

        private void EnsureSession()
        {
            if (session != RuleRegistry.Runtime)
                ResetPatrol();
        }

        private void ResetPatrol()
        {
            session = RuleRegistry.Runtime;
            origin = transform.position;
            waypoint = 0;
            unseenTime = 0f;
            state = PatrolState.Patrolling;
        }
    }
}
