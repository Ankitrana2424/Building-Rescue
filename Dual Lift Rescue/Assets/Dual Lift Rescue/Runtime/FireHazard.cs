using UnityEngine;

namespace DualLiftRescue
{
    public sealed class FireHazard : MonoBehaviour
    {
        public const float GraceSeconds = 0.65f;
        private const float SpreadCabinDamageScale = 0.45f;

        [SerializeField] private Transform[] flames;
        [SerializeField] private Transform[] smoke;
        [SerializeField] private Transform warning;
        [SerializeField] private LiftCabin cabin;
        [SerializeField] private int floor;
        [SerializeField] private float damagePerSecond;
        private float stoppedTime;
        private Transform[] cracks;
        private Transform[] debris;
        private bool visualsInitialized;
        private int shownCracks = -1;
        private static readonly Vector2[] CrackPoints =
        {
            new(-0.05f, 0.98f), new(0.16f, 0.79f), new(0.05f, 0.65f),
            new(0.25f, 0.44f), new(0.15f, 0.33f), new(0.34f, 0.13f)
        };

        public bool IsBlue => transform.localPosition.x < 0f;
        public float IgnitionTime { get; private set; }
        public bool Burning { get; private set; }
        public bool Preheating { get; private set; }

        public LiftCabin Cabin => cabin;
        public int Floor => floor;
        public bool IsWarning => stoppedTime > 0f;

        public Vector3 LabelAnchor => warning.position + Vector3.back * 0.48f;
        public bool IsNear => Mathf.Abs(cabin.transform.localPosition.y / LinkedLiftController.FloorHeight - floor) < 0.65f;

        public void Configure(Transform[] fire, Transform[] puffs, Transform beacon, LiftCabin lift, FireLanding landing)
        {
            flames = fire;
            smoke = puffs;
            warning = beacon;
            cabin = lift;
            floor = landing.Floor - 1;
            damagePerSecond = landing.DamagePerSecond;
        }

        public FireHazard CloneToFloor(int targetFloor, float ignitionTime)
        {
            FireHazard copy = Instantiate(this, transform.parent);
            copy.name = $"{(IsBlue ? "Blue" : "Orange")} F{targetFloor + 1} fire spread";
            copy.transform.localPosition += Vector3.up * ((targetFloor - floor) * LinkedLiftController.FloorHeight);
            copy.floor = targetFloor;
            copy.damagePerSecond *= SpreadCabinDamageScale;
            copy.InitializeSpread(ignitionTime);
            return copy;
        }

        public void InitializeSpread(float ignitionTime)
        {
            IgnitionTime = ignitionTime;
            Material dark = warning.GetChild(0).GetComponent<Renderer>().sharedMaterial;
            cracks = new Transform[CrackPoints.Length - 1];
            debris = new Transform[3];
            for (int i = 0; i < cracks.Length; i++)
            {
                Vector2 from = CrackPoints[i];
                Vector2 to = CrackPoints[i + 1];
                Vector2 center = (from + to) * 0.5f;
                Vector2 delta = to - from;
                Transform piece = cracks[i] = CreateFragment("Wall fracture", dark);
                piece.localPosition = new Vector3(center.x * (IsBlue ? -1f : 1f), center.y, 0.18f);
                piece.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x * (IsBlue ? -1f : 1f)) * Mathf.Rad2Deg);
                piece.localScale = new Vector3(delta.magnitude + 0.025f, 0.031f, 0.025f);
            }

            for (int i = 0; i < debris.Length; i++)
            {
                Transform chip = debris[i] = CreateFragment("Falling masonry", dark);
                chip.localScale = Vector3.one * (0.045f + 0.018f * i);
                chip.gameObject.SetActive(false);
            }
        }

        private Transform CreateFragment(string objectName, Material material)
        {
            GameObject fragment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fragment.name = objectName;
            Collider collider = fragment.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            fragment.GetComponent<Renderer>().sharedMaterial = material;
            fragment.transform.SetParent(transform, false);
            return fragment.transform;
        }

        public void UpdateFire(float elapsed, float warningTime, float clock)
        {
            float age = elapsed - IgnitionTime;
            bool burning = age >= 0f;
            bool preheating = !burning && age >= -warningTime;
            if (!visualsInitialized || Burning != burning || Preheating != preheating)
            {
                Burning = burning;
                Preheating = preheating;
                visualsInitialized = true;
                warning.gameObject.SetActive(Burning || Preheating);
                foreach (Transform flame in flames)
                    flame.gameObject.SetActive(Burning);
                foreach (Transform puff in smoke)
                    puff.gameObject.SetActive(Burning || Preheating);
            }
            int initialCracks = IgnitionTime > 0f ? 3 : 2;
            int visibleCracks = Burning
                ? Mathf.Min(initialCracks + Mathf.FloorToInt(age * 0.7f), cracks.Length)
                : Preheating ? 1 + Mathf.FloorToInt(warningTime - (IgnitionTime - elapsed)) : 0;
            if (shownCracks != visibleCracks)
            {
                shownCracks = visibleCracks;
                for (int i = 0; i < cracks.Length; i++)
                    cracks[i].gameObject.SetActive(i < visibleCracks);
            }

            for (int i = 0; i < debris.Length; i++)
            {
                float fall = age - i * 0.19f;
                bool visible = Burning && fall > 0f && fall < 0.7f;
                Transform chip = debris[i];
                if (chip.gameObject.activeSelf != visible)
                    chip.gameObject.SetActive(visible);
                if (visible)
                {
                    float side = IsBlue ? -1f : 1f;
                    chip.localPosition = new Vector3(side * (0.09f + i * 0.08f + fall * 0.31f),
                        0.87f - fall * fall * 1.6f, -0.28f - fall * 0.3f);
                    chip.localRotation = Quaternion.Euler(29f * i + 240f * fall, 0f, 180f * fall);
                }
            }

            if (Burning || Preheating)
                Animate(clock);
        }

        public void ResetHazard() => stoppedTime = 0f;

        public void Animate(float clock)
        {
            bool near = IsNear;
            warning.localScale = Vector3.one * (near ? 1f + 0.24f * Mathf.Sin(clock * 16f) : 0.86f);

            for (int i = 0; i < flames.Length; i++)
            {
                float flicker = Mathf.Sin(clock * (10f + i) + i * 2.1f);
                flames[i].localScale = new Vector3(0.34f, 0.49f + 0.14f * flicker, 0.29f);
                flames[i].localRotation = Quaternion.Euler(0f, 42f * i, 10f * flicker);
            }

            for (int i = 0; i < smoke.Length; i++)
            {
                float phase = Mathf.Repeat(clock * 0.75f + i / (float)smoke.Length, 1f);
                smoke[i].localPosition = new Vector3(-0.30f * phase, 0.47f + 0.57f * phase, 0.18f);
                smoke[i].localScale = Vector3.one * (0.12f + 0.23f * Mathf.Sin(phase * Mathf.PI));
            }

        }

        // Hit points accrue only for the part of this frame after the warning interval.
        public float TickExposure(float cabinFloor, bool stationary, float dt)
        {
            if (!Burning || Mathf.Abs(cabinFloor - floor) > 0.04f)
            {
                stoppedTime = 0f;
                return 0f;
            }

            if (!stationary)
                return 0f;

            float previous = Mathf.Max(0f, stoppedTime - GraceSeconds);
            stoppedTime += dt;
            return damagePerSecond * (Mathf.Max(0f, stoppedTime - GraceSeconds) - previous);
        }
    }
}
