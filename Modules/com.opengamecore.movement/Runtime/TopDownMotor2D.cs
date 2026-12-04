using UnityEngine;

namespace OpenGameCore.Movement
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    [AddComponentMenu("OpenGameCore/Movement/Top Down Motor 2D")]
    public sealed class TopDownMotor2D : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float speed = 5f;

        private Rigidbody2D body;
        private Vector2 moveInput;

        public Vector2 Facing { get; private set; } = Vector2.right;

        public void SetMoveInput(Vector2 input)
        {
            if (!float.IsFinite(input.x) || !float.IsFinite(input.y))
            {
                Stop();
                return;
            }

            float largest = Mathf.Max(Mathf.Abs(input.x), Mathf.Abs(input.y));
            moveInput = largest > 1f ? (input / largest).normalized : Vector2.ClampMagnitude(input, 1f);
            if (moveInput != Vector2.zero)
                Facing = moveInput.normalized;
        }

        public void Stop() => moveInput = Vector2.zero;

        private void Reset()
        {
            var rigidbody = GetComponent<Rigidbody2D>();
            rigidbody.gravityScale = 0f;
            rigidbody.freezeRotation = true;
        }

        private void OnEnable() => body = GetComponent<Rigidbody2D>();

        private void FixedUpdate()
        {
            if (body.bodyType != RigidbodyType2D.Static)
                body.linearVelocity = moveInput * Mathf.Max(0f, speed);
        }

        private void OnDisable()
        {
            Stop();
            if (body != null && body.bodyType != RigidbodyType2D.Static)
                body.linearVelocity = Vector2.zero;
        }
    }
}
