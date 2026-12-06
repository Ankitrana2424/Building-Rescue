using UnityEngine;
using UnityEngine.UI;

namespace DualLiftRescue
{
    internal sealed class CampaignMenu
    {
        private static readonly string[] UpgradeNames = { "Capacity", "Lift speed", "Door motors", "Fire shielding" };

        private readonly GameManager game;
        private readonly RectTransform backdrop;
        private readonly RectTransform missionPage;
        private readonly RectTransform upgradePage;
        private readonly Text title;
        private readonly Text balance;
        private readonly Text[] missionButtons = new Text[MissionCatalog.Count];
        private readonly Text[] upgradeButtons = new Text[4];
        private readonly Text[] upgradeStats = new Text[4];

        public bool IsOpen => backdrop.gameObject.activeSelf;

        public CampaignMenu(GameHUD ui, RectTransform root, GameManager game)
        {
            this.game = game;
            backdrop = GameHUD.Plate("Campaign menu", root, Vector2.zero, new Vector2(540f, 960f), new Color(0.02f, 0.05f, 0.08f, 0.91f));
            backdrop.GetComponent<Image>().raycastTarget = true;
            var card = GameHUD.Plate("Campaign card", backdrop, Vector2.zero, new Vector2(494f, 790f), GameHUD.Ink);
            title = ui.MakeText("Title", card, new Vector2(-48f, 339f), new Vector2(360f, 48f), "", 31, Color.white);
            title.alignment = TextAnchor.MiddleLeft;
            ui.MakeButton("Close", card, new Vector2(192f, 341f), new Vector2(65f, 50f), "×", Close);
            balance = ui.MakeText("Credits", card, new Vector2(0f, 293f), new Vector2(432f, 37f), "", 17, GameHUD.Amber);
            balance.alignment = TextAnchor.MiddleLeft;

            missionPage = GameHUD.Plate("Mission list", card, new Vector2(0f, -28f), new Vector2(466f, 580f), GameHUD.Ink);
            for (int i = 0; i < missionButtons.Length; i++)
            {
                int index = i;
                missionButtons[i] = ui.MakeButton($"Mission {i + 1}", missionPage, new Vector2(0f, 258f - i * 57f),
                    new Vector2(442f, 49f), "", () => game.GoToMission(index));
                missionButtons[i].fontSize = 20;
            }
            ui.MakeText("Rating guide", missionPage, new Vector2(0f, -288f), new Vector2(448f, 38f),
                "Earn stars for rescues, time and heat safety.", 15, GameHUD.Muted, FontStyle.Normal);

            upgradePage = GameHUD.Plate("Workshop", card, new Vector2(0f, -28f), new Vector2(466f, 580f), GameHUD.Ink);
            for (int i = 0; i < UpgradeNames.Length; i++)
            {
                var kind = (UpgradeKind)i;
                var row = GameHUD.Plate(UpgradeNames[i], upgradePage, new Vector2(0f, 225f - i * 130f),
                    new Vector2(442f, 109f), new Color(0.09f, 0.17f, 0.23f));
                ui.MakeText("Upgrade", row, new Vector2(-68f, 19f), new Vector2(260f, 34f), UpgradeNames[i], 22, Color.white).alignment = TextAnchor.MiddleLeft;
                upgradeStats[i] = ui.MakeText("Stats", row, new Vector2(-68f, -17f), new Vector2(260f, 33f), "", 17, GameHUD.Muted, FontStyle.Normal);
                upgradeStats[i].alignment = TextAnchor.MiddleLeft;
                upgradeButtons[i] = ui.MakeButton("Buy", row, new Vector2(147f, 0f), new Vector2(126f, 61f), "", () =>
                {
                    if (game.TryBuy(kind))
                        RefreshUpgrades();
                });
                upgradeButtons[i].fontSize = 18;
            }

            ui.MakeText("How to earn credits", upgradePage, new Vector2(0f, -279f), new Vector2(448f, 53f),
                "Earn credits for first clears and new stars.\nUpgrades apply to both lifts.", 17, GameHUD.Muted);
            Close();
        }

        public void ShowMissions()
        {
            title.text = "Missions";
            missionPage.gameObject.SetActive(true);
            upgradePage.gameObject.SetActive(false);
            balance.text = $"{game.Progress.Credits} credits";
            for (int i = 0; i < missionButtons.Length; i++)
            {
                bool unlocked = game.Progress.IsUnlocked(i);
                int best = game.Progress.BestStars(i);
                missionButtons[i].text = $"{i + 1:00}   {MissionCatalog.Get(i).Name}    {(unlocked ? $"{best}/3 stars" : "Locked")}";
                missionButtons[i].transform.parent.GetComponent<Button>().interactable = unlocked;
            }
            backdrop.gameObject.SetActive(true);
        }

        public void ShowUpgrades()
        {
            title.text = "Lift upgrades";
            missionPage.gameObject.SetActive(false);
            upgradePage.gameObject.SetActive(true);
            RefreshUpgrades();
            backdrop.gameObject.SetActive(true);
        }

        public void Close() => backdrop.gameObject.SetActive(false);

        private void RefreshUpgrades()
        {
            CampaignProgress progress = game.Progress;
            balance.text = $"{progress.Credits} credits";
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                var kind = (UpgradeKind)i;
                int tier = progress.Tier(kind);
                bool max = tier == CampaignProgress.MaxTier;
                upgradeStats[i].text = max ? Describe(kind, tier) : $"{Describe(kind, tier)}  →  {Describe(kind, tier + 1)}";
                upgradeButtons[i].text = max ? "Maxed" : $"Buy · {progress.Cost(kind)}";
                upgradeButtons[i].transform.parent.GetComponent<Button>().interactable = progress.CanBuy(kind);
            }
        }

        private static string Describe(UpgradeKind kind, int tier)
        {
            var tuning = new LiftTuning(tier, tier, tier, tier);
            switch (kind)
            {
                case UpgradeKind.Capacity: return $"{tuning.Capacity} seats";
                case UpgradeKind.Speed: return $"{tuning.SpeedScale:0.00}×";
                case UpgradeKind.Doors: return $"{tuning.DoorSeconds:0.00}s";
                default: return $"{Mathf.RoundToInt(tuning.HeatMultiplier * 100f)}% heat";
            }
        }
    }
}
