using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// Ticks the level-pack gadgets after the board tilt has been applied.
    /// Blocks first, then plates, then doors, so a plate sees the crate's
    /// current position in the same physics step.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class GadgetRig : MonoBehaviour
    {
        [SerializeField] private MazeTiltController tilt;
        [SerializeField] private BallController ball;
        [SerializeField] private TiltBlock[] blocks;
        [SerializeField] private PressurePlate[] plates;
        [SerializeField] private PanelDoor[] doors;

        public TiltBlock[] Blocks => blocks;
        public PressurePlate[] Plates => plates;
        public PanelDoor[] Doors => doors;

        public void Configure(MazeTiltController boardTilt, TiltBlock[] blockList,
            PressurePlate[] plateList, PanelDoor[] doorList)
        {
            tilt = boardTilt;
            blocks = blockList;
            plates = plateList;
            doors = doorList;
        }

        public void BindBall(BallController ballController)
        {
            ball = ballController;
        }

        private void OnEnable()
        {
            SetGadgetObjectsActive(true);
            if (tilt != null) ResetGadgets();
        }

        private void OnDisable()
        {
            SetGadgetObjectsActive(false);
        }

        public void SetGadgetsActive(bool active)
        {
            SetGadgetObjectsActive(active);
        }

        private void SetGadgetObjectsActive(bool active)
        {
            if (blocks != null)
                foreach (var block in blocks)
                    if (block != null) block.gameObject.SetActive(active);
            if (plates != null)
                foreach (var plate in plates)
                    if (plate != null) plate.gameObject.SetActive(active);
            if (doors != null)
                foreach (var door in doors)
                    if (door != null) door.gameObject.SetActive(active);
        }

        public void ResetGadgets()
        {
            if (tilt == null || tilt.Body == null) return;
            var rotation = tilt.CommandedRotation;
            var board = tilt.Body;
            if (blocks != null)
                foreach (var block in blocks)
                    if (block != null) block.ResetBlock(board, rotation);
            if (plates != null)
                foreach (var plate in plates)
                    if (plate != null) plate.ResetPlate();
            if (doors != null)
                foreach (var door in doors)
                    if (door != null) door.ResetClosed(board, rotation);
        }

        private void FixedUpdate()
        {
            if (tilt == null || !tilt.AcceptingTilt) return;

            var board = tilt.Body;
            var rotation = tilt.CommandedRotation;
            float deltaTime = Time.fixedDeltaTime;

            if (blocks != null)
                foreach (var block in blocks)
                    if (block != null) block.Tick(board, rotation, deltaTime);

            if (plates != null)
                foreach (var plate in plates)
                    if (plate != null) plate.Evaluate();

            if (doors == null || doors.Length == 0) return;
            Vector3 ballWorld = ball != null ? ball.Body.position : Vector3.zero;
            Vector3 ballLocal = Quaternion.Inverse(rotation) * (ballWorld - board.position);
            foreach (var door in doors)
            {
                if (door == null) continue;
                bool inside = Mathf.Abs(ballLocal.x - door.Anchor.x) < 0.9f &&
                              Mathf.Abs(ballLocal.z - door.Anchor.z) < 0.9f &&
                              ballLocal.y < 1.3f;
                door.Tick(board, rotation, deltaTime, ballWorld, inside);
            }
        }
    }
}
