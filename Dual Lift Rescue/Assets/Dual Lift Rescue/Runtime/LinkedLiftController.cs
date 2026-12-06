using UnityEngine;

namespace DualLiftRescue
{
    public sealed class LinkedLiftController : MonoBehaviour
    {
        public const float FloorHeight = 1.38f;

        [SerializeField] private LiftCabin blue;
        [SerializeField] private LiftCabin orange;
        [SerializeField] private int topFloor = 5;

        private float target;
        private float velocity;
        private bool settled;
        private float speedScale = 1f;

        public int Top => topFloor;
        public bool IsStationary => Mathf.Abs(velocity) < 0.08f && Mathf.Abs(Position - target) < 0.02f;
        public LiftCabin Blue => blue;
        public LiftCabin Orange => orange;
        public float Position { get; private set; }
        public bool IsDragging { get; private set; }
        public bool AtFloor => settled;
        public int Floor => Mathf.RoundToInt(Position);
        public int Direction => Mathf.Abs(target - Position) < 0.015f ? 0 : (target > Position ? 1 : -1);

        public void Configure(LiftCabin left, LiftCabin right, int highestFloor)
        {
            blue = left;
            orange = right;
            topFloor = highestFloor;
        }

        public void ResetLifts(LiftTuning tuning)
        {
            speedScale = tuning.SpeedScale;
            IsDragging = false;
            target = velocity = 0f;
            settled = true;
            blue.ResetCabin(tuning.Capacity);
            orange.ResetCabin(tuning.Capacity);
            ApplyPositions(0f);
        }

        public void BeginDrag()
        {
            IsDragging = true;
            target = Position;
        }

        public void DragTo(float position)
        {
            target = Mathf.Clamp(position, 0f, Top);
        }

        public void EndDrag()
        {
            IsDragging = false;
            target = Mathf.RoundToInt(target);
        }

        public void Step(int direction)
        {
            target = Mathf.Clamp(Mathf.RoundToInt(target) + direction, 0, Top);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f)
                return;

            float position = Mathf.SmoothDamp(Position, target, ref velocity, (IsDragging ? 0.10f : 0.16f) / speedScale, 9f * speedScale, dt);
            settled = !IsDragging && Mathf.Abs(position - target) < 0.012f && Mathf.Abs(velocity) < 0.18f;
            if (Mathf.Abs(position - target) < 0.001f || settled)
            {
                position = target;
                velocity = 0f;
            }

            // Both cabin decks use the same coordinate, including their subtle arrival overshoot.
            float bounce = IsDragging || settled ? 0f : 0.025f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(Mathf.Abs(position - target) / 0.25f));
            float displayed = Mathf.Clamp(position + Mathf.Sign(velocity) * bounce, 0f, Top);
            Position = position;
            blue.SetFloor(displayed);
            orange.SetFloor(Top - displayed);
        }

        private void ApplyPositions(float position)
        {
            Position = position;
            blue.SetFloor(position);
            orange.SetFloor(Top - position);
        }
    }
}
