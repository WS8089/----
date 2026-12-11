using UnityEngine;

namespace BearPi.TiltMaze
{
    public enum TiltBlockKind { Wall, Crate }

    /// <summary>
    /// A kinematic block that slides along one board-local axis.
    /// Gravity comes from the tilted board; an optional spring pulls it home.
    /// Wall blocks use friction so they stay where they are pushed; crates and
    /// spring walls return when the board is levelled.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class TiltBlock : MonoBehaviour
    {
        [SerializeField] private TiltBlockKind kind;
        [SerializeField] private Vector3 home;
        [SerializeField] private Vector3 axis = Vector3.forward;
        [SerializeField, Min(0.1f)] private float travel = 1.75f;
        [SerializeField, Min(0f)] private float spring;
        [SerializeField, Min(0f)] private float friction = 0.5f;
        [SerializeField, Min(0.01f)] private float damping = 2.6f;
        [SerializeField, Min(0.1f)] private float speedLimit = 3.2f;

        private Rigidbody body;
        private float offset;
        private float speed;

        public TiltBlockKind Kind => kind;
        public float Offset => offset;
        public float Travel => travel;
        public bool Seated => offset >= travel - 0.08f;
        public bool AtHome => offset <= 0.08f;
        public Vector3 Axis => axis;
        public bool Spring => spring > 0f;
        public Vector3 LocalPosition => home + axis * offset;

        private void Awake() => body = GetComponent<Rigidbody>();

        private Rigidbody Body
        {
            get
            {
                if (body == null) body = GetComponent<Rigidbody>();
                return body;
            }
        }

        public void Configure(TiltBlockKind blockKind, Vector3 homePosition, Vector3 railAxis,
            float railTravel, float springStrength, float dampingRate, float maxSpeed)
        {
            kind = blockKind;
            home = homePosition;
            axis = railAxis.normalized;
            travel = Mathf.Max(0.1f, railTravel);
            spring = springStrength;
            damping = dampingRate;
            speedLimit = maxSpeed;
            friction = spring > 0f ? 0.05f : 0.5f;
            offset = 0f;
            speed = 0f;
        }

        public void ResetBlock(Rigidbody board, Quaternion rotation)
        {
            offset = 0f;
            speed = 0f;
            Snap(board, rotation);
        }

        public void Snap(Rigidbody board, Quaternion rotation)
        {
            var target = Body;
            target.position = board.position + rotation * LocalPosition;
            target.rotation = rotation;
        }

        public void Tick(Rigidbody board, Quaternion rotation, float deltaTime)
        {
            Vector3 gravityLocal = Quaternion.Inverse(rotation) * Physics.gravity;
            float slope = Vector3.Dot(gravityLocal, axis);
            float springAccel = spring > 0f ? -spring * (offset / travel) : 0f;
            float accel = slope + springAccel;

            if (Mathf.Abs(accel) <= friction && Mathf.Abs(speed) < 0.05f)
            {
                speed = 0f;
            }
            else
            {
                speed += accel * deltaTime;
                speed *= Mathf.Exp(-damping * deltaTime);
            }

            speed = Mathf.Clamp(speed, -speedLimit, speedLimit);
            offset = Mathf.Clamp(offset + speed * deltaTime, 0f, travel);
            if ((offset <= 0f && speed < 0f) || (offset >= travel && speed > 0f))
            {
                speed = 0f;
            }

            Snap(board, rotation);
        }
    }
}
