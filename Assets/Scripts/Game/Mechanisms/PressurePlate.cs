using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>
    /// Detects a TiltBlock parked on a pad. The check uses board-local
    /// positions, so it does not depend on trigger contacts or ball speed.
    /// </summary>
    public sealed class PressurePlate : MonoBehaviour
    {
        [SerializeField] private Vector3 anchor;
        [SerializeField, Min(0.1f)] private float radius = 0.42f;
        [SerializeField] private TiltBlock target;
        [SerializeField] private PanelDoor door;
        [SerializeField] private GameObject glow;

        private bool pressed;

        public bool Pressed => pressed;
        public Vector3 Anchor => anchor;
        public TiltBlock Target => target;
        public PanelDoor Door => door;

        public void Configure(Vector3 plateAnchor, float plateRadius, TiltBlock block,
            PanelDoor gate, GameObject glowObject)
        {
            anchor = plateAnchor;
            radius = Mathf.Max(0.1f, plateRadius);
            target = block;
            door = gate;
            glow = glowObject;
            pressed = false;
            if (glow != null) glow.SetActive(false);
        }

        public void Evaluate()
        {
            bool next = false;
            if (target != null)
            {
                Vector3 local = target.LocalPosition;
                float dx = local.x - anchor.x;
                float dz = local.z - anchor.z;
                next = dx * dx + dz * dz <= radius * radius;
            }

            pressed = next;
            if (glow != null && glow.activeSelf != pressed)
            {
                glow.SetActive(pressed);
            }
            if (door != null)
            {
                door.SetOpen(pressed);
            }
        }

        public void ResetPlate()
        {
            pressed = false;
            if (glow != null) glow.SetActive(false);
            if (door != null) door.SetOpen(false);
        }
    }
}
