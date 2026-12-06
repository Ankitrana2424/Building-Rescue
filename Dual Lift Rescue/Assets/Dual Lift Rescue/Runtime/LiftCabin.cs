using UnityEngine;

namespace DualLiftRescue
{
    public sealed class LiftCabin : MonoBehaviour
    {
        [SerializeField] private Transform nearDoor;
        [SerializeField] private Transform farDoor;
        [SerializeField] private float roomSide;

        private Vector3 nearClosed;
        private Vector3 farClosed;

        public int Occupants { get; private set; }
        public int Capacity { get; private set; }
        public HeatHealth Health { get; } = new();
        public Vector3 LabelAnchor => transform.TransformPoint(0f, 1.035f, -0.51f);

        public void Configure(Transform firstPanel, Transform secondPanel, float side)
        {
            nearDoor = firstPanel;
            farDoor = secondPanel;
            roomSide = side;
        }

        public void ResetCabin(int capacity)
        {
            Occupants = 0;
            Capacity = capacity;
            Health.Reset();
            nearClosed = new Vector3(roomSide * 0.47f, 0.48f, -0.17f);
            farClosed = new Vector3(roomSide * 0.47f, 0.48f, 0.17f);
            SetDoors(0f);
        }

        public void SetFloor(float floor)
        {
            Vector3 position = transform.localPosition;
            position.y = floor * LinkedLiftController.FloorHeight;
            transform.localPosition = position;
        }

        public void SetDoors(float open)
        {
            nearDoor.localPosition = nearClosed + Vector3.back * (open * 0.33f);
            farDoor.localPosition = farClosed + Vector3.forward * (open * 0.33f);
        }

        public Vector3 Seat(int index) => transform.TransformPoint(index % 2 == 0 ? 0.20f : -0.20f,
            0f, index < 2 ? -0.19f : 0.20f);
        public Vector3 Exit(int index) => transform.TransformPoint(roomSide * (1.48f + 0.23f * index),
            0f, index % 2 == 0 ? -0.15f : 0.20f);

        public void Board() => Occupants++;
        public void Unload() => Occupants--;
    }
}
