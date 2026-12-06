using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DualLiftRescue
{
    public sealed class GameHUD : MonoBehaviour
    {
        internal static readonly Color Ink = new Color32(34, 29, 37, 255);
        internal static readonly Color Muted = new Color32(210, 197, 187, 255);
        internal static readonly Color Mint = new Color32(144, 231, 187, 255);
        internal static readonly Color Amber = new Color32(255, 198, 113, 255);
        private static readonly Color Blue = new(0.59f, 0.81f, 1f);
        private static readonly Color Red = new(1f, 0.43f, 0.39f);
        private static readonly Color Brass = new Color32(171, 117, 70, 255);
        private static readonly Color Control = new Color32(68, 53, 64, 255);
        private static readonly Color Track = new Color32(77, 63, 73, 255);
        private static readonly Vector2 ReferenceSize = new(540f, 960f);
        private const float TopPosition = 440f;
        private const float BottomPosition = -435f;

        private GameManager game;
        private Camera levelCamera;
        private static Sprite roundedSurface;
        private static Sprite meterFillSprite;
        private IReadOnlyList<FireHazard> hazards;
        private PassengerController[] passengers;
        private RectTransform root;
        private RectTransform top;
        private RectTransform panel;
        private RectTransform dispatch;
        private RectTransform health;
        private Text hazardStatus;
        private Text temperature;
        private Text[] hazardLabels;
        private Text[] passengerLabels;
        private Text[] capacity;
        private Text[] floors;
        private Text rescued;
        private Text timer;
        private Text blueHealth;
        private Text orangeHealth;
        private Image rescueProgress;
        private Image blueMeter;
        private Image orangeMeter;
        private Text panelTitle;
        private Text panelBody;
        private Text panelReward;
        private Text actionText;
        private RectTransform resultNav;
        private Text nextText;
        private CampaignMenu menu;
        private Font font;
        private Canvas canvas;
        private int shownTime = -1;
        private int shownRescued = -1;
        private GameManager.GameState shownState;
        private bool firstFrame = true;

        public bool MenuOpen => menu != null && menu.IsOpen;

        public void Initialize(GameManager manager, Camera camera, IReadOnlyList<FireHazard> fires, PassengerController[] residents)
        {
            game = manager;
            levelCamera = camera;
            hazards = fires;
            passengers = residents;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();

            root = Rect("Portrait HUD", canvas.transform, Vector2.zero, ReferenceSize);
            top = Plate("Rescue status", root, new Vector2(0f, TopPosition), new Vector2(444f, 54f), Ink);
            MakeButton("Pause", top, new Vector2(-193f, 0f), new Vector2(43f, 42f), "Ⅱ", game.TogglePause);
            Text level = MakeText("Level", top, new Vector2(-119f, 10f), new Vector2(94f, 15f),
                $"LEVEL {game.MissionIndex + 1:00}", 11, Muted);
            level.alignment = TextAnchor.MiddleLeft;
            Text missionName = MakeText("Mission name", top, new Vector2(-100f, -8f), new Vector2(132f, 22f),
                game.Mission.Name, 16, Color.white);
            missionName.alignment = TextAnchor.MiddleLeft;
            Divider(top, -29f);
            Divider(top, 80f);
            MakeText("Rescue label", top, new Vector2(24f, 11f), new Vector2(88f, 15f), "RESCUED", 11, Muted);
            rescued = MakeText("Rescued", top, new Vector2(24f, -5f), new Vector2(88f, 26f), "", 21, Mint);
            rescueProgress = MakeMeter(top, new Vector2(24f, -20f), 49f, Mint, 2f);
            MakeText("Time label", top, new Vector2(128f, 11f), new Vector2(82f, 15f), "TIME LEFT", 11, Muted);
            timer = MakeText("Timer", top, new Vector2(128f, -7f), new Vector2(82f, 24f), "", 21, Color.white);
            MakeButton("Restart", top, new Vector2(193f, 0f), new Vector2(43f, 42f), "↻", game.Restart);
            floors = new Text[game.Mission.Floors];
            for (int i = 0; i < floors.Length; i++)
                floors[i] = Badge("F" + (i + 1), root, new Vector2(31f, 18f), Color.white, 12);
            capacity = new[] {
                Badge("Blue capacity", root, new Vector2(46f, 18f), Blue, 13),
                Badge("Orange capacity", root, new Vector2(46f, 18f), Amber, 13)
            };
            hazardLabels = new Text[hazards.Count];
            for (int i = 0; i < hazardLabels.Length; i++)
                hazardLabels[i] = Badge("!", root, new Vector2(20f, 20f), Amber, 15);
            passengerLabels = new Text[passengers.Length];
            for (int i = 0; i < passengerLabels.Length; i++)
                passengerLabels[i] = Badge("Passenger heat", root, new Vector2(35f, 16f), Red, 12);

            dispatch = Plate("Dispatch", root, new Vector2(0f, BottomPosition), new Vector2(444f, 62f), Ink);
            MakeText("Brief", dispatch, new Vector2(0f, 19f), new Vector2(424f, 19f), game.Mission.Brief,
                13, Muted, FontStyle.Normal);
            string controls = Application.isMobilePlatform ? "Drag to move" : "Drag or W / S";
            MakeText("Controls", dispatch, new Vector2(-138f, -9f), new Vector2(135f, 27f), controls, 14, Mint);
            MakeButton("Missions", dispatch, new Vector2(-3f, -9f), new Vector2(107f, 36f), "Missions", OpenMissions).fontSize = 16;
            MakeButton("Upgrades", dispatch, new Vector2(125f, -9f), new Vector2(116f, 36f), "Upgrades", OpenUpgrades).fontSize = 16;

            health = Plate("Cabin health", root, new Vector2(0f, BottomPosition), new Vector2(444f, 62f), Ink);
            blueHealth = MakeText("Blue health", health, new Vector2(-107f, 16f), new Vector2(194f, 18f), "", 14, Blue);
            orangeHealth = MakeText("Orange health", health, new Vector2(107f, 16f), new Vector2(194f, 18f), "", 14, Amber);
            blueMeter = MakeMeter(health, new Vector2(-107f, 4f), 172f, Blue, 3f);
            orangeMeter = MakeMeter(health, new Vector2(107f, 4f), 172f, Amber, 3f);
            RectTransform incident = Plate("Incident status", health, new Vector2(0f, -14f), new Vector2(423f, 23f), Control);
            temperature = MakeText("Tower temperature", incident, new Vector2(-145f, 0f), new Vector2(122f, 20f), "", 13, Amber);
            hazardStatus = MakeText("Fire status", incident, new Vector2(61f, 0f), new Vector2(287f, 20f), "", 13, Muted);
            panel = Plate("Overlay", root, Vector2.zero, new Vector2(540f, 960f), new Color(0.024f, 0.05f, 0.08f, 0.81f));
            panel.GetComponent<Image>().raycastTarget = true;
            Plate("Result card", panel, Vector2.zero, new Vector2(468f, 332f), Ink);
            panelTitle = MakeText("Title", panel, new Vector2(0f, 118f), new Vector2(445f, 56f), "", 33, Color.white);
            panelBody = MakeText("Summary", panel, new Vector2(0f, 66f), new Vector2(438f, 37f), "", 19, Muted);
            panelReward = MakeText("Rating", panel, new Vector2(0f, 22f), new Vector2(446f, 37f), "", 20, Amber);
            actionText = MakeButton("Continue", panel, new Vector2(0f, -31f), new Vector2(398f, 49f), "", MainResultAction);
            resultNav = Rect("Result navigation", panel, new Vector2(0f, -98f), new Vector2(440f, 67f));
            MakeButton("Missions", resultNav, new Vector2(-148f, 0f), new Vector2(139f, 51f), "Missions", OpenMissions).fontSize = 18;
            MakeButton("Upgrades", resultNav, Vector2.zero, new Vector2(139f, 51f), "Upgrades", OpenUpgrades).fontSize = 18;
            nextText = MakeButton("Replay", resultNav, new Vector2(148f, 0f), new Vector2(139f, 51f), "REPLAY", game.Restart);
            nextText.fontSize = 18;

            menu = new CampaignMenu(this, root, game);
            panel.gameObject.SetActive(false);
        }

        private void OpenMissions()
        {
            if (game.CanPrepare)
            {
                game.EndPointerGesture();
                menu.ShowMissions();
            }
        }

        private void OpenUpgrades()
        {
            if (game.CanPrepare)
            {
                game.EndPointerGesture();
                menu.ShowUpgrades();
            }
        }

        public void CloseMenu() => menu?.Close();

        public bool BlocksDrag(Vector2 point) => MenuOpen ||
            RectTransformUtility.RectangleContainsScreenPoint(top, point) ||
            (dispatch.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(dispatch, point));

        private void MainResultAction()
        {
            if (game.State == GameManager.GameState.Paused)
                game.TogglePause();
            else if (game.State == GameManager.GameState.Won && game.MissionIndex + 1 < MissionCatalog.Count)
                game.GoToMission(game.MissionIndex + 1);
            else
                game.Restart();
        }

        private void LateUpdate()
        {
            if (game == null)
                return;

            Rect safe = Screen.safeArea;
            float scale = canvas.scaleFactor;
            float topOffset = Mathf.Max(0f, root.rect.height * 0.5f - (safe.yMax - Screen.height * 0.5f) / scale);
            float bottomOffset = Mathf.Max(0f, root.rect.height * 0.5f - (Screen.height * 0.5f - safe.yMin) / scale);
            top.anchoredPosition = new Vector2(0f, TopPosition - topOffset);
            dispatch.anchoredPosition = new Vector2(0f, BottomPosition + bottomOffset);
            health.anchoredPosition = dispatch.anchoredPosition;

            if (firstFrame || shownState != game.State)
            {
                shownState = game.State;
                firstFrame = false;
                dispatch.gameObject.SetActive(shownState == GameManager.GameState.Ready);
                health.gameObject.SetActive(shownState == GameManager.GameState.Running);
                bool overlay = shownState != GameManager.GameState.Ready && shownState != GameManager.GameState.Running;
                panel.gameObject.SetActive(overlay);
                if (overlay)
                    UpdateOverlay();
            }

            int seconds = Mathf.CeilToInt(game.TimeLeft);
            if (seconds != shownTime)
            {
                shownTime = seconds;
                timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
                timer.color = seconds <= 10 ? Amber : Color.white;
            }

            if (shownRescued != game.Rescued)
            {
                shownRescued = game.Rescued;
                rescued.text = $"{shownRescued}/{game.PassengerCount}";
                rescueProgress.fillAmount = shownRescued / (float)game.PassengerCount;
            }

            for (int i = 0; i < floors.Length; i++)
                ProjectBadge(floors[i], new Vector3(-2.64f * game.Mission.WidthScale, 0.82f + i * LinkedLiftController.FloorHeight, -0.80f));

            int direction = shownState == GameManager.GameState.Ready ? 1 : game.Lifts.Direction;
            UpdateCapacity(capacity[0], game.Lifts.Blue, direction);
            UpdateCapacity(capacity[1], game.Lifts.Orange, -direction);

            string degrees = $"TOWER  {game.Fire.Temperature}°C";
            if (temperature.text != degrees)
                temperature.text = degrees;
            temperature.color = game.Fire.Temperature >= 120 ? Red : Amber;

            FireHazard next = game.Fire.NextLanding;
            string status = game.HeatDamageActive ? "Taking heat · Move away" :
                game.HeatWarning ? "Hot landing · Move soon" :
                next == null ? "Rescue before heat builds" :
                $"{(next.IsBlue ? "BLUE" : "ORANGE")} F{next.Floor + 1} ignites in {game.Fire.SecondsToSpread}s";
            if (hazardStatus.text != status)
            {
                hazardStatus.text = status;
                hazardStatus.color = game.HeatDamageActive ? Red : game.HeatWarning || game.Fire.SecondsToSpread is > 0 and <= 3 ? Amber : Muted;
            }

            for (int i = 0; i < hazards.Count; i++)
            {
                FireHazard hazard = hazards[i];
                Text warning = hazardLabels[i];
                warning.transform.parent.gameObject.SetActive(hazard.Burning || hazard.Preheating);
                if (!hazard.Burning && !hazard.Preheating)
                    continue;
                ProjectBadge(warning, hazard.LabelAnchor);
                float pulse = hazard.IsNear ? 1f + 0.15f * Mathf.Sin(Time.unscaledTime * 16f) : 1f;
                warning.transform.parent.localScale = Vector3.one * pulse;
                warning.color = hazard.Burning ? Red : Amber;
            }

            int blueRiderHealth = 100;
            int orangeRiderHealth = 100;
            for (int i = 0; i < passengers.Length; i++)
            {
                PassengerController passenger = passengers[i];
                Text label = passengerLabels[i];
                int hp = passenger.Health.Percent;
                if (passenger.Onboard)
                {
                    if (passenger.Cabin == game.Lifts.Blue)
                        blueRiderHealth = Mathf.Min(blueRiderHealth, hp);
                    else
                        orangeRiderHealth = Mathf.Min(orangeRiderHealth, hp);
                }

                bool visible = passenger.gameObject.activeSelf && !passenger.Rescued && !passenger.Onboard && hp < 100;
                label.transform.parent.gameObject.SetActive(visible);
                if (visible)
                {
                    label.text = $"{hp}%";
                    ProjectBadge(label, passenger.LabelAnchor);
                }
            }

            UpdateHeat(blueHealth, blueMeter, "Blue", game.Lifts.Blue.Health.Percent, blueRiderHealth, Blue);
            UpdateHeat(orangeHealth, orangeMeter, "Orange", game.Lifts.Orange.Health.Percent, orangeRiderHealth, Amber);
        }

        private void UpdateOverlay()
        {
            bool won = shownState == GameManager.GameState.Won;
            bool paused = shownState == GameManager.GameState.Paused;
            bool finalMission = game.MissionIndex + 1 == MissionCatalog.Count;
            panelTitle.color = won ? Mint : paused ? Color.white : Red;
            panelTitle.fontSize = game.LossReason.StartsWith("RESIDENT LOST", System.StringComparison.Ordinal) ? 24 : 33;
            panelTitle.text = won ? (finalMission ? "CAMPAIGN COMPLETE" : "ALL RESCUED!") : paused ? "PAUSED" : game.LossReason;
            panelBody.text = paused ? game.Mission.Name : $"{game.Rescued}/{game.PassengerCount} SAVED   ·   {Mathf.CeilToInt(game.TimeLeft)}s LEFT";
            panelReward.text = won ? $"{game.ResultStars}/3 STARS   ·   +{game.EarnedCredits} CREDITS" : "";
            actionText.text = won ? (finalMission ? "REPLAY" : "NEXT MISSION") : paused ? "RESUME" : "RETRY";
            resultNav.gameObject.SetActive(!paused);
            nextText.transform.parent.gameObject.SetActive(won && !finalMission);
        }

        private void UpdateCapacity(Text label, LiftCabin cabin, int direction)
        {
            string arrow = direction == 0 ? "" : direction > 0 ? "↑ " : "↓ ";
            string value = $"{arrow}{cabin.Occupants}/{cabin.Capacity}";
            if (label.text != value)
                label.text = value;
            ProjectBadge(label, cabin.LabelAnchor);
        }

        private static void UpdateHeat(Text label, Image meter, string name, int health, int riderHealth, Color baseColor)
        {
            string value = riderHealth < 100 ? $"{name} {health}%  ·  Rider {riderHealth}%" : $"{name} lift  {health}%";
            label.fontSize = riderHealth < 100 ? 12 : 14;
            meter.fillAmount = health * 0.01f;
            meter.color = health <= 30 ? Red : baseColor;
            if (label.text != value)
                label.text = value;
            label.color = Mathf.Min(health, riderHealth) <= 30 ? Red : baseColor;
        }

        private void ProjectBadge(Text text, Vector3 world)
        {
            Vector3 viewport = levelCamera.WorldToViewportPoint(world);
            Rect cameraRect = levelCamera.rect;
            Vector2 point = cameraRect.position + Vector2.Scale(cameraRect.size, new Vector2(viewport.x, viewport.y));
            // CanvasScaler Expand uses the smaller of the width and height scale factors.
            // The canvas rect can still hold its unscaled size before the canvas render pass.
            float aspect = levelCamera.aspect * cameraRect.height / cameraRect.width;
            Vector2 layout = new(Mathf.Max(ReferenceSize.x, ReferenceSize.y * aspect),
                Mathf.Max(ReferenceSize.y, ReferenceSize.x / aspect));
            ((RectTransform)text.transform.parent).anchoredPosition =
                Vector2.Scale(point - Vector2.one * 0.5f, layout);
        }

        private Text Badge(string title, Transform parent, Vector2 size, Color color, int fontSize)
        {
            RectTransform badge = Plate(title, parent, Vector2.zero, size, Ink);
            return MakeText("Label", badge, Vector2.zero, size, title, fontSize, color);
        }

        internal Text MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string title,
            UnityEngine.Events.UnityAction click)
        {
            RectTransform plate = Plate(name, parent, position, size, Control);
            Image image = plate.GetComponent<Image>();
            image.raycastTarget = true;
            Button button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.91f, 0.97f, 1f);
            colors.pressedColor = new Color(0.63f, 0.77f, 0.85f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            return MakeText("Button text", plate, Vector2.zero, size, title, size.x < 70f ? 23 : 19, Color.white);
        }

        internal Text MakeText(string name, Transform parent, Vector2 position, Vector2 size, string value, int fontSize, Color color, FontStyle style = FontStyle.Bold)
        {
            RectTransform transform = Rect(name, parent, position, size);
            Text text = transform.gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.font = font;
            text.fontStyle = style;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.text = value;
            return text;
        }

        internal static RectTransform Plate(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            RectTransform transform = Rect(name, parent, position, size);
            Image image = transform.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (color.a == 1f && Mathf.Min(size.x, size.y) >= 16f)
            {
                image.sprite = RoundedSurface();
                image.type = Image.Type.Sliced;
            }
            return transform;
        }

        private static void Divider(Transform parent, float x)
        {
            Plate("Divider", parent, new Vector2(x, 0f), new Vector2(1f, 26f), Brass);
        }

        private static Image MakeMeter(Transform parent, Vector2 position, float width, Color accent, float height)
        {
            RectTransform track = Plate("Meter track", parent, position, new Vector2(width, height), Track);
            Image fill = Plate("Meter fill", track, Vector2.zero, track.sizeDelta, accent).GetComponent<Image>();
            fill.sprite = MeterFillSprite();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            return fill;
        }

        private static Sprite MeterFillSprite()
        {
            if (!meterFillSprite)
            {
                meterFillSprite = Sprite.Create(RoundedSurface().texture, new Rect(10f, 10f, 4f, 4f), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
                meterFillSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            return meterFillSprite;
        }

        private static Sprite RoundedSurface()
        {
            if (roundedSurface)
                return roundedSurface;

            const int size = 24;
            const float radius = 8f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HUD rounded surface",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - radius));
                    byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            roundedSurface = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            roundedSurface.hideFlags = HideFlags.HideAndDontSave;
            return roundedSurface;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var transform = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            transform.SetParent(parent, false);
            transform.anchoredPosition = position;
            transform.sizeDelta = size;
            return transform;
        }
    }
}
