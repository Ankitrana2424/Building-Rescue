using System.Collections.Generic;

namespace DualLiftRescue
{
    public enum LiftSide { Blue, Orange }

    public readonly struct Pickup
    {
        public readonly LiftSide Side;
        public readonly int Floor;
        public readonly int Count;

        public Pickup(LiftSide side, int floor, int count)
        {
            Side = side;
            Floor = floor;
            Count = count;
        }
    }

    public readonly struct FireLanding
    {
        public readonly LiftSide Side;
        public readonly int Floor;
        public readonly float DamagePerSecond;

        public FireLanding(LiftSide side, int floor, float damagePerSecond)
        {
            Side = side;
            Floor = floor;
            DamagePerSecond = damagePerSecond;
        }
    }

    public sealed class Mission
    {
        public string Name { get; }
        public string Brief { get; }
        public int Floors { get; }
        public float WidthScale => 1f + (Floors - 6) * 0.12f;
        public int TimeLimit { get; }
        public int BonusTime { get; }
        public IReadOnlyList<Pickup> Pickups { get; }
        public IReadOnlyList<FireLanding> Fires { get; }

        public Mission(string name, string brief, int floors, int timeLimit, int bonusTime, Pickup[] pickups, FireLanding[] fires)
        {
            Name = name;
            Brief = brief;
            Floors = floors;
            TimeLimit = timeLimit;
            BonusTime = bonusTime;
            Pickups = System.Array.AsReadOnly(pickups);
            Fires = System.Array.AsReadOnly(fires);
        }

        public bool HasPickup(LiftSide side, int floor)
        {
            foreach (Pickup pickup in Pickups)
                if (pickup.Side == side && pickup.Floor == floor)
                    return true;
            return false;
        }

        public bool HasFire(LiftSide side, int floor)
        {
            foreach (FireLanding fire in Fires)
                if (fire.Side == side && fire.Floor == floor)
                    return true;
            return false;
        }
    }

    public static class MissionCatalog
    {
        // Mission floors are one-based. The controller converts them to zero-based lift coordinates.
        private static readonly Mission[] Missions =
        {
            new("First Response", "Find the paired pickups. Keep moving past fire.", 6, 60, 44,
                new[] { B(2), B(4), O(5), O(3) },
                new[] { Fire(LiftSide.Blue, 3, 22) }),

            new("Overflow", "Two crowded landings. Empty the lifts between trips.", 6, 46, 31,
                new[] { B(2, 2), B(4), O(5, 2), O(3) },
                new[] { Fire(LiftSide.Orange, 4, 25) }),

            new("Crossed Routes", "A safe pickup can line up with fire in the other shaft.", 7, 44, 29,
                new[] { B(2, 2), B(5, 2), O(4, 2), O(2, 2) },
                new[] { Fire(LiftSide.Blue, 4, 26), Fire(LiftSide.Orange, 3, 26) }),

            new("Hot Pickup", "Residents are waiting at a burning landing. Board and move.", 7, 42, 28,
                new[] { B(3, 2), B(5, 2), O(6, 2), O(3, 2) },
                new[] { Fire(LiftSide.Blue, 3, 29), Fire(LiftSide.Orange, 4, 26) }),

            new("East Tower", "Eight floors and uneven demand. Plan pickups in pairs.", 8, 41, 25,
                new[] { B(2, 2), B(5, 2), B(7), O(7, 2), O(4), O(2, 2) },
                new[] { Fire(LiftSide.Blue, 4, 30), Fire(LiftSide.Orange, 5, 28), Fire(LiftSide.Orange, 2, 28) }),

            new("Two Alarm", "Both cabins can overheat at the same linked stop.", 8, 40, 24,
                new[] { B(2, 2), B(4, 2), B(6, 2), O(7, 2), O(5, 2), O(3, 2) },
                new[] { Fire(LiftSide.Blue, 4, 31), Fire(LiftSide.Orange, 5, 31), Fire(LiftSide.Blue, 7, 30) }),

            new("Split Shift", "Three people share one landing. Return for anyone left behind.", 9, 47, 26,
                new[] { B(2, 3), B(5, 2), B(8, 2), O(8, 2), O(6, 2), O(3, 3) },
                new[] { Fire(LiftSide.Orange, 6, 33), Fire(LiftSide.Blue, 5, 34), Fire(LiftSide.Orange, 2, 32) }),

            new("Fire Line", "Plan your load around three hot pickup stops.", 9, 41, 24,
                new[] { B(2, 2), B(4, 2), B(6, 2), B(8, 2), O(8, 2), O(6, 2), O(4, 2), O(2, 2) },
                new[] { Fire(LiftSide.Blue, 4, 35), Fire(LiftSide.Orange, 4, 35), Fire(LiftSide.Orange, 2, 34) }),

            new("High Rise", "Ten floors. Prioritize full loads and minimize long trips.", 10, 45, 23,
                new[] { B(2, 2), B(5, 3), B(7, 2), B(9, 2), O(9, 2), O(7, 2), O(4, 3), O(2, 2) },
                new[] { Fire(LiftSide.Blue, 5, 36), Fire(LiftSide.Orange, 7, 35), Fire(LiftSide.Blue, 8, 35), Fire(LiftSide.Orange, 4, 37) }),

            new("Final Dispatch", "Four hot landings and twenty residents. Every trip counts.", 10, 42, 21,
                new[] { B(2, 3), B(4, 2), B(6, 3), B(8, 2), O(9, 3), O(7, 2), O(5, 2), O(3, 3) },
                new[] { Fire(LiftSide.Blue, 4, 38), Fire(LiftSide.Orange, 7, 38), Fire(LiftSide.Blue, 6, 37), Fire(LiftSide.Orange, 3, 37) })
        };

        public static int Count => Missions.Length;
        public static Mission Get(int index) => Missions[index];
        public static string SceneName(int index) => index == 0 ? "Rescue Mission" : $"Rescue Mission {index + 1:00}";

        private static Pickup B(int floor, int count = 1) => new(LiftSide.Blue, floor, count);
        private static Pickup O(int floor, int count = 1) => new(LiftSide.Orange, floor, count);
        private static FireLanding Fire(LiftSide side, int floor, float rate) => new(side, floor, rate);
    }
}
