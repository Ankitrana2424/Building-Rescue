using UnityEngine;

namespace DualLiftRescue
{
    public sealed class PassengerController : MonoBehaviour
    {
        [SerializeField] private LiftCabin cabin;
        [SerializeField] private int floor;
        [SerializeField] private Transform model;
        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Transform arm;

        private Transform waitingParent;
        private Vector3 waitingPosition;
        private Vector3 pathStart;
        private Vector3 pathEnd;
        private bool walking;

        public LiftCabin Cabin => cabin;
        public int Floor => floor;
        public bool Onboard { get; private set; }
        public bool Rescued { get; private set; }
        public HeatHealth Health { get; } = new();
        public Vector3 LabelAnchor => transform.TransformPoint(0f, 0.96f, -0.20f);

        public void Configure(LiftCabin lift, int landing, Transform body, Transform left, Transform right, Transform waveArm)
        {
            cabin = lift;
            floor = landing;
            model = body;
            leftLeg = left;
            rightLeg = right;
            arm = waveArm;
        }

        private void Awake()
        {
            waitingParent = transform.parent;
            waitingPosition = transform.localPosition;
        }

        public void ResetPassenger()
        {
            transform.SetParent(waitingParent, false);
            transform.localPosition = waitingPosition;
            Onboard = Rescued = walking = false;
            Health.Reset();
            gameObject.SetActive(true);
            Animate(0f);
        }

        public void BeginWalk(Vector3 destination)
        {
            pathStart = transform.position;
            pathEnd = destination;
            walking = true;
        }

        public void Walk(float progress)
        {
            transform.position = Vector3.Lerp(pathStart, pathEnd, Mathf.SmoothStep(0f, 1f, progress));
            float stride = Mathf.Sin(progress * Mathf.PI * 7f);
            leftLeg.localRotation = Quaternion.Euler(32f * stride, 0f, 0f);
            rightLeg.localRotation = Quaternion.Euler(-32f * stride, 0f, 0f);
            model.localPosition = new Vector3(0f, 0.05f * Mathf.Abs(stride), 0f);
        }

        public void FinishBoarding()
        {
            walking = false;
            Onboard = true;
            transform.SetParent(cabin.transform, true);
            cabin.Board();
        }

        public void FinishRescue()
        {
            walking = Onboard = false;
            Rescued = true;
            cabin.Unload();
            gameObject.SetActive(false);
        }

        public void Animate(float clock)
        {
            if (walking || Rescued)
                return;

            float wave = Mathf.Sin(clock * 4.8f + floor);
            model.localPosition = new Vector3(0f, 0.017f * (1f + wave), 0f);
            leftLeg.localRotation = rightLeg.localRotation = Quaternion.identity;
            arm.localRotation = Quaternion.Euler(0f, 0f, Onboard ? 0f : 17f + 12f * wave);
        }
    }
}
