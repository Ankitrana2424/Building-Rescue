using System;
using UnityEngine;

namespace DualLiftRescue
{
    public enum UpgradeKind { Capacity, Speed, Doors, Shielding }

    public readonly struct LiftTuning
    {
        public const int BaseCapacity = 2;
        public int Capacity { get; }
        public float SpeedScale { get; }
        public float DoorSeconds { get; }
        public float HeatMultiplier { get; }

        public LiftTuning(int capacityTier, int speedTier, int doorTier, int shieldTier)
        {
            Capacity = BaseCapacity + capacityTier;
            SpeedScale = 1f + 0.24f * speedTier;
            DoorSeconds = 0.22f - 0.06f * doorTier;
            HeatMultiplier = 1f - 0.25f * shieldTier;
        }
    }

    public sealed class CampaignProgress
    {
        public const int MaxTier = 2;
        public const string SaveKey = "DualLiftRescue.Campaign.v1";

        [Serializable]
        private sealed class SaveData
        {
            public int credits;
            public int[] stars = new int[MissionCatalog.Count];
            public int[] upgrades = new int[4];
        }

        private readonly SaveData data;
        private readonly Action<string> write;

        public int Credits => data.credits;
        public LiftTuning Tuning => new(Tier(UpgradeKind.Capacity), Tier(UpgradeKind.Speed),
            Tier(UpgradeKind.Doors), Tier(UpgradeKind.Shielding));

        public CampaignProgress(string json = "", Action<string> write = null)
        {
            this.write = write;
            SaveData loaded = null;
            if (!string.IsNullOrWhiteSpace(json))
            {
                try { loaded = JsonUtility.FromJson<SaveData>(json); }
                catch (ArgumentException) { }
            }

            data = loaded ?? new SaveData();
            data.credits = Mathf.Clamp(data.credits, 0, 1000000);
            Array.Resize(ref data.stars, MissionCatalog.Count);
            Array.Resize(ref data.upgrades, 4);
            for (int i = 0; i < data.stars.Length; i++)
                data.stars[i] = Mathf.Clamp(data.stars[i], 0, 3);
            for (int i = 0; i < data.upgrades.Length; i++)
                data.upgrades[i] = Mathf.Clamp(data.upgrades[i], 0, MaxTier);
        }

        public static CampaignProgress Load() => new(PlayerPrefs.GetString(SaveKey), json =>
        {
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
        });

        public int BestStars(int mission) => data.stars[mission];
        public bool IsUnlocked(int mission) => mission >= 0 && mission < MissionCatalog.Count &&
            (mission == 0 || BestStars(mission - 1) > 0);

        public int Tier(UpgradeKind kind) => data.upgrades[(int)kind];
        public int Cost(UpgradeKind kind) => Tier(kind) == 0 ? 100 : 210;
        public bool CanBuy(UpgradeKind kind) => Tier(kind) < MaxTier && Credits >= Cost(kind);

        public bool TryBuy(UpgradeKind kind)
        {
            if (!CanBuy(kind))
                return false;

            data.credits -= Cost(kind);
            data.upgrades[(int)kind]++;
            Save();
            return true;
        }

        public int RecordWin(int mission, int stars)
        {
            int previous = data.stars[mission];
            stars = Mathf.Clamp(stars, 1, 3);
            if (stars <= previous)
                return 0;

            int earned = (previous == 0 ? 100 : 0) + 35 * (stars - Mathf.Max(previous, 1));
            data.stars[mission] = stars;
            data.credits += earned;
            Save();
            return earned;
        }

        private void Save() => write?.Invoke(JsonUtility.ToJson(data));
    }
}
