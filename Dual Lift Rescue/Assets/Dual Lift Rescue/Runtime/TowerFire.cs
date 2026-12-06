using System.Collections.Generic;
using UnityEngine;

namespace DualLiftRescue
{
    public sealed class TowerFire
    {
        private const float LeadTime = 3f;
        private const float ResidentGrace = 12.5f;
        private readonly List<FireHazard> landings = new();
        private readonly float residentRate;
        private float elapsed;

        public IReadOnlyList<FireHazard> Landings => landings;
        public int Temperature { get; private set; }
        public FireHazard NextLanding { get; private set; }
        public int SecondsToSpread { get; private set; }

        public TowerFire(FireHazard[] startingFires, int top, int missionIndex)
        {
            float spreadInterval = Mathf.Lerp(13f, 6.5f, missionIndex / (float)(MissionCatalog.Count - 1));
            residentRate = 4.5f + missionIndex * 0.20f;
            AddShaft(startingFires, top, spreadInterval, true);
            AddShaft(startingFires, top, spreadInterval, false);
            foreach (FireHazard seed in startingFires)
                seed.InitializeSpread(0f);
            Reset();
        }

        private void AddShaft(FireHazard[] seeds, int top, float interval, bool blueSide)
        {
            var byFloor = new FireHazard[top];
            foreach (FireHazard seed in seeds)
                if (seed.IsBlue == blueSide)
                    byFloor[seed.Floor] = seed;

            FireHazard nearestSeed = null;
            for (int floor = 1; floor < top; floor++)
            {
                FireHazard landing = byFloor[floor];
                if (landing)
                {
                    nearestSeed = landing;
                }
                else if (nearestSeed)
                {
                    landing = nearestSeed.CloneToFloor(floor, interval * (floor - nearestSeed.Floor));
                }
                else
                {
                    continue;
                }
                landings.Add(landing);
            }
        }

        public void Reset()
        {
            elapsed = 0f;
            Tick(0f, 0f);
            foreach (FireHazard fire in landings)
                fire.ResetHazard();
        }

        public void Tick(float dt, float clock)
        {
            elapsed += dt;
            int active = 0;
            float next = float.PositiveInfinity;
            NextLanding = null;
            foreach (FireHazard fire in landings)
            {
                fire.UpdateFire(elapsed, LeadTime, clock);
                if (fire.Burning)
                {
                    active++;
                }
                else if (fire.IgnitionTime < next)
                {
                    next = fire.IgnitionTime;
                    NextLanding = fire;
                }
            }

            Temperature = Mathf.RoundToInt(Mathf.Min(250f, 32f + active * 8f + elapsed * 2.1f));
            SecondsToSpread = NextLanding == null ? 0 : Mathf.CeilToInt(next - elapsed);
        }

        public float ResidentDamage(PassengerController passenger, float dt)
        {
            if (passenger.Onboard || passenger.Rescued)
                return 0f;

            foreach (FireHazard fire in landings)
            {
                if (!fire.Burning || fire.Cabin != passenger.Cabin || fire.Floor != passenger.Floor)
                    continue;

                float age = elapsed - fire.IgnitionTime;
                float exposure = Mathf.Clamp(age - ResidentGrace, 0f, dt);
                float temperatureScale = 1f + Mathf.InverseLerp(55f, 195f, Temperature) * 0.35f;
                return exposure * residentRate * temperatureScale;
            }
            return 0f;
        }
    }
}
