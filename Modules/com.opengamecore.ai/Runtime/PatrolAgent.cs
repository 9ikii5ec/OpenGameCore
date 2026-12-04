using UnityEngine;

namespace OpenGameCore.AI
{
    public enum PatrolState
    {
        Patrolling = 0,
        Alert = 1,
        Returning = 2
    }

    public enum PatrolPlane
    {
        World = 0,
        XY = 1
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
        [SerializeField] private PatrolPlane plane;
        [SerializeField, Tooltip("World-space offsets from the agent's starting position.")]
        private Vector3[] waypoints = { Vector3.zero, new Vector3(4f, 0f, 0f) };
        [SerializeField, Min(0f)] private float speed = 2f;
        [SerializeField, Min(0f)] private float detectionRange = 1.5f;
        [SerializeField, Min(0f)] private float alertRange = 2f;
        [SerializeField, Min(0f)] private float alertDelay = 1f;

        private RuleRegistry session;
        private Rigidbody2D body2D;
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

        private void OnEnable()
        {
            body2D = GetComponent<Rigidbody2D>();
            EnsureSession();
        }

        private void Update()
        {
            if (!UsesBody2D)
                Tick(Time.deltaTime);
        }

        private void FixedUpdate()
        {
            if (UsesBody2D)
                Tick(Time.fixedDeltaTime);
        }

        private bool UsesBody2D => plane == PatrolPlane.XY && body2D != null;

        private void Tick(float deltaTime)
        {
            EnsureSession();

            if (state == PatrolState.Alert)
            {
                UpdateAlert(deltaTime);
                return;
            }

            if (IsTargetInRange(detectionRange))
            {
                unseenTime = 0f;
                Transition(PatrolState.Alert, DetectedSignal);
                return;
            }

            if (!MoveToWaypoint(deltaTime))
                return;

            if (waypoints != null && waypoints.Length > 0)
                waypoint = (waypoint + 1) % waypoints.Length;
            if (state == PatrolState.Returning)
                Transition(PatrolState.Patrolling, PatrolResumedSignal);
        }

        internal void ConfigureLine(GameContext game, Transform detectionTarget, float distance, float moveSpeed,
            float range, float delay, PatrolPlane patrolPlane)
        {
            context = game;
            target = detectionTarget;
            plane = patrolPlane;
            body2D = GetComponent<Rigidbody2D>();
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

        private bool IsTargetInRange(float range)
        {
            if (target == null)
                return false;

            float distance = plane == PatrolPlane.XY
                ? Vector2.Distance(UsesBody2D ? body2D.position : (Vector2)transform.position, target.position)
                : Vector3.Distance(transform.position, target.position);
            return distance <= Mathf.Max(0f, range);
        }

        private bool MoveToWaypoint(float deltaTime)
        {
            Vector3 destination = waypoints == null || waypoints.Length == 0 ? origin : origin + waypoints[waypoint];
            float step = Mathf.Max(0f, speed) * deltaTime;
            if (UsesBody2D)
            {
                if (body2D.position == (Vector2)destination)
                    return true;
                if (body2D.bodyType != RigidbodyType2D.Static)
                    body2D.MovePosition(Vector2.MoveTowards(body2D.position, destination, step));
                return false;
            }

            if (plane == PatrolPlane.XY)
                destination.z = transform.position.z;
            transform.position = Vector3.MoveTowards(transform.position, destination, step);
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
            if (UsesBody2D)
            {
                origin.x = body2D.position.x;
                origin.y = body2D.position.y;
            }
            waypoint = 0;
            unseenTime = 0f;
            state = PatrolState.Patrolling;
        }
    }
}
