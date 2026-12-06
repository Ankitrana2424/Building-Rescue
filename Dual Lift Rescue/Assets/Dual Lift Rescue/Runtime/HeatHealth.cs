using UnityEngine;

namespace DualLiftRescue
{
    public sealed class HeatHealth
    {
        public float Fraction { get; private set; } = 1f;
        public bool Failed => Fraction <= 0f;
        public int Percent => Mathf.CeilToInt(100f * Fraction);

        public void Reset() => Fraction = 1f;
        public void Damage(float points) => Fraction = Mathf.Max(0f, Fraction - 0.01f * points);
    }
}
