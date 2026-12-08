using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// A portcullis-style panel that rises when a plate is pressed.
    /// It keeps itself open while the ball is inside its cell, then closes
    /// after a short grace delay so the panel cannot pin the ball.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PanelDoor : MonoBehaviour
    {
        [SerializeField] private Vector3 anchor;
        [SerializeField, Min(0.1f)] private float closedHeight = 0.42f;
        [SerializeField, Min(0.1f)] private float openHeight = 1.48f;
        [SerializeField, Min(0.1f)] private float speed = 3f;
        [SerializeField, Min(0f)] private float closeDelay = 0.25f;

        private Rigidbody body;
        [SerializeField] private Quaternion localRotation = Quaternion.identity;
        private float openness;
        private bool wantedOpen;
        private float closeAt;

        public float Openness => openness;
        public bool IsOpen => openness > 0.9f;
        public Vector3 Anchor => anchor;

        private void Awake() => body = GetComponent<Rigidbody>();

        private Rigidbody Body
        {
            get
            {
                if (body == null) body = GetComponent<Rigidbody>();
                return body;
            }
        }

        public void Configure(Vector3 doorAnchor, float panelClosedHeight, float panelOpenHeight,
            float moveSpeed, float delay, bool alongZ = false)
        {
            anchor = doorAnchor;
            closedHeight = Mathf.Max(0.1f, panelClosedHeight);
            openHeight = Mathf.Max(0.1f, panelOpenHeight);
            speed = Mathf.Max(0.1f, moveSpeed);
            closeDelay = Mathf.Max(0f, delay);
            localRotation = alongZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            openness = 0f;
            wantedOpen = false;
            closeAt = 0f;
        }

        public void SetOpen(bool open)
        {
            if (open)
            {
                wantedOpen = true;
                return;
            }

            if (wantedOpen)
            {
                wantedOpen = false;
                closeAt = Time.time + closeDelay;
            }
        }

        public void Tick(Rigidbody board, Quaternion rotation, float deltaTime,
            Vector3 ballWorld, bool ballInside)
        {
            bool keepForBall = ballInside && (wantedOpen || openness > 0.05f);
            bool requested = wantedOpen || Time.time < closeAt || keepForBall;
            float target = requested ? 1f : 0f;
            float rate = speed / Mathf.Max(openHeight, 0.01f);
            openness = Mathf.MoveTowards(openness, target, rate * deltaTime);

            Vector3 local = anchor + Vector3.up * (closedHeight + openHeight * openness);
            Body.Move(board.position + rotation * local, rotation * localRotation);
        }

        public void ResetClosed(Rigidbody board, Quaternion rotation)
        {
            wantedOpen = false;
            openness = 0f;
            closeAt = 0f;
            Body.position = board.position + rotation * (anchor + Vector3.up * closedHeight);
            Body.rotation = rotation * localRotation;
        }
    }
}

