using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

namespace DualLiftRescue
{
    public sealed class GameManager : MonoBehaviour
    {
        public enum GameState { Ready, Running, Paused, Won, Lost }
        private enum DoorPhase { Closed, Opening, Walking, Closing }

        [SerializeField] private Camera levelCamera;
        [SerializeField] private LinkedLiftController lifts;
        [SerializeField] private PassengerController[] passengers;
        [SerializeField] private FireHazard[] hazards;
        [SerializeField] private int missionIndex;
        [SerializeField] private ParticleSystem[] rescueEffects;
        [SerializeField] private GameHUD hud;

        private DoorPhase phase;
        private PassengerController[] walking;
        private LiftTuning tuning;
        private float baseCameraSize;
        private int walkingCount;
        private bool unloading;
        private bool loadingMission;
        private float phaseTime;
        private float clock;

        private bool pointerArmed;
        private TouchControl activeTouch;
        private Mouse activeMouse;
        private float dragStartY;
        private float dragStartPosition;
        private GameState previousState;

        public GameState State { get; private set; }
        public float TimeLeft { get; private set; }
        public int Rescued { get; private set; }
        public bool IsDocking => phase != DoorPhase.Closed;
        public bool HeatWarning { get; private set; }
        public bool HeatDamageActive { get; private set; }
        public string LossReason { get; private set; }
        public int ResultStars { get; private set; }
        public int EarnedCredits { get; private set; }
        public int MissionIndex => missionIndex;
        public Mission Mission => MissionCatalog.Get(missionIndex);
        public CampaignProgress Progress { get; private set; }
        public int PassengerCount => passengers.Length;
        public LinkedLiftController Lifts => lifts;
        public TowerFire Fire { get; private set; }

        public void Configure(Camera camera, LinkedLiftController controller, PassengerController[] residents,
            FireHazard[] fires, ParticleSystem[] effects, GameHUD gameHud, int index)
        {
            levelCamera = camera;
            lifts = controller;
            passengers = residents;
            hazards = fires;
            missionIndex = index;
            rescueEffects = effects;
            hud = gameHud;
        }

        private void Start()
        {
            if (Application.isMobilePlatform)
            {
                Screen.orientation = ScreenOrientation.Portrait;
                Application.targetFrameRate = 60;
            }

            Progress = CampaignProgress.Load();
            baseCameraSize = levelCamera.orthographicSize;
            walking = new PassengerController[passengers.Length];
            Fire = new TowerFire(hazards, lifts.Top, missionIndex);
            hud.Initialize(this, levelCamera, Fire.Landings, passengers);
            Restart();
        }

        public void Restart()
        {
            State = GameState.Ready;
            TimeLeft = Mission.TimeLimit;
            Rescued = 0;
            clock = phaseTime = 0f;
            LossReason = "";
            ResultStars = EarnedCredits = 0;
            HeatWarning = HeatDamageActive = false;
            tuning = Progress.Tuning;
            hud.CloseMenu();
            phase = DoorPhase.Closed;
            walkingCount = 0;
            pointerArmed = false;
            activeTouch = null;
            activeMouse = null;
            System.Array.Clear(walking, 0, walking.Length);
            lifts.ResetLifts(tuning);
            Fire.Reset();

            foreach (PassengerController passenger in passengers)
                passenger.ResetPassenger();
            foreach (ParticleSystem effect in rescueEffects)
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public bool CanPrepare => !loadingMission &&
            (State == GameState.Ready || State == GameState.Won || State == GameState.Lost);

        public bool TryBuy(UpgradeKind kind)
        {
            if (!CanPrepare || !Progress.TryBuy(kind))
                return false;

            // A purchased upgrade applies immediately when dispatch has yet to start.
            if (State == GameState.Ready)
            {
                tuning = Progress.Tuning;
                lifts.ResetLifts(tuning);
            }
            return true;
        }

        public void GoToMission(int index)
        {
            if (!CanPrepare || !Progress.IsUnlocked(index))
                return;

            if (index == missionIndex)
            {
                Restart();
                return;
            }

            loadingMission = true;
            SceneManager.LoadSceneAsync(MissionCatalog.SceneName(index));
        }

        public void TogglePause()
        {
            if (State == GameState.Paused)
            {
                State = previousState;
                foreach (ParticleSystem effect in rescueEffects)
                    if (effect.isPaused)
                        effect.Play();
                return;
            }

            if (State != GameState.Ready && State != GameState.Running)
                return;

            CancelPointer();
            previousState = State;
            State = GameState.Paused;
            foreach (ParticleSystem effect in rescueEffects)
                if (effect.isPlaying)
                    effect.Pause();
        }

        public void EndPointerGesture() => CancelPointer();

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                CancelPointer();
        }

        private void Update()
        {
            if (loadingMission)
                return;

            levelCamera.orthographicSize = baseCameraSize * Mathf.Max(1f, (9f / 16f) / levelCamera.aspect);
            ReadInput();

            if (State == GameState.Paused || State == GameState.Won || State == GameState.Lost || hud.MenuOpen)
                return;

            float dt = Time.deltaTime;
            clock += dt;
            foreach (PassengerController passenger in passengers)
                passenger.Animate(clock);
            if (State != GameState.Running)
            {
                Fire.Tick(0f, clock);
                return;
            }

            // Keep door cycles and heat exposure consistent on slow frames.
            while (dt > 0f && State == GameState.Running)
            {
                float step = Mathf.Min(dt, 1f / 60f);
                TickDispatch(step);
                dt -= step;
            }
        }

        private void TickDispatch(float dt)
        {
            Fire.Tick(dt, clock);
            if (Rescued < passengers.Length)
                TimeLeft = Mathf.Max(0f, TimeLeft - dt);
            if (TimeLeft <= 0f)
            {
                Fail("TIME UP!");
                return;
            }

            if (!IsDocking)
                lifts.Tick(dt);
            TickHeat(dt);
            if (State == GameState.Running)
                TickDocking(dt);
        }

        private void TickHeat(float dt)
        {
            HeatWarning = HeatDamageActive = false;
            foreach (PassengerController passenger in passengers)
            {
                float ambientDamage = Fire.ResidentDamage(passenger, dt);
                if (ambientDamage <= 0f)
                    continue;

                passenger.Health.Damage(ambientDamage);
                if (passenger.Health.Failed)
                {
                    LoseResident(passenger);
                    return;
                }
            }

            foreach (FireHazard hazard in Fire.Landings)
            {
                LiftCabin cabin = hazard.Cabin;
                float position = cabin == lifts.Blue ? lifts.Position : lifts.Top - lifts.Position;
                float damage = hazard.TickExposure(position, lifts.IsStationary, dt);
                HeatWarning |= hazard.IsWarning;
                if (damage <= 0f)
                    continue;

                HeatDamageActive = true;
                cabin.Health.Damage(damage * tuning.HeatMultiplier);
                if (cabin.Health.Failed)
                {
                    Fail(cabin == lifts.Blue ? "BLUE LIFT FAILED" : "ORANGE LIFT FAILED");
                    return;
                }

                foreach (PassengerController passenger in passengers)
                {
                    if (passenger.Rescued || passenger.Cabin != cabin ||
                        (!passenger.Onboard && passenger.Floor != hazard.Floor))
                        continue;

                    // The cabin's shielding protects riders. Residents at the landing are exposed.
                    passenger.Health.Damage(damage * (passenger.Onboard ? 0.68f * tuning.HeatMultiplier : 0.85f));
                    if (passenger.Health.Failed)
                    {
                        LoseResident(passenger);
                        return;
                    }
                }
            }
        }

        private void LoseResident(PassengerController passenger)
        {
            passenger.gameObject.SetActive(false);
            string side = passenger.Cabin == lifts.Blue ? "BLUE" : "ORANGE";
            int floor = passenger.Onboard
                ? (passenger.Cabin == lifts.Blue ? lifts.Floor : lifts.Top - lifts.Floor)
                : passenger.Floor;
            Fail($"RESIDENT LOST · {side} F{floor + 1}");
        }

        private void Fail(string reason)
        {
            CancelPointer();
            LossReason = reason;
            State = GameState.Lost;
        }

        private void FinishMission()
        {
            bool earnedTimeStar = TimeLeft >= Mission.BonusTime;
            bool earnedSafetyStar = lifts.Blue.Health.Fraction >= 0.80f && lifts.Orange.Health.Fraction >= 0.80f;
            foreach (PassengerController passenger in passengers)
                earnedSafetyStar &= passenger.Health.Fraction >= 0.80f;
            ResultStars = 1 + (earnedTimeStar ? 1 : 0) + (earnedSafetyStar ? 1 : 0);
            EarnedCredits = Progress.RecordWin(missionIndex, ResultStars);
            State = GameState.Won;
        }

        private void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (hud.MenuOpen)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    hud.CloseMenu();
                return;
            }
            if (keyboard != null)
            {
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    Restart();
                    return;
                }
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame)
                    TogglePause();
            }

            if ((State != GameState.Ready && State != GameState.Running) || IsDocking)
                return;

            if (!lifts.IsDragging && keyboard != null)
            {
                bool up = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame;
                bool down = keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame;
                if (up != down)
                {
                    CancelPointer();
                    lifts.Step(up ? 1 : -1);
                    State = GameState.Running;
                }
            }

            if (!pointerArmed && !TryArmPointer())
                return;

            bool pressed = activeTouch != null ? activeTouch.press.isPressed : activeMouse.leftButton.isPressed;
            bool released = activeTouch != null ? activeTouch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Ended
                : activeMouse.leftButton.wasReleasedThisFrame;
            if (!pressed && !released)
            {
                CancelPointer();
                return;
            }

            float y = activeTouch != null ? activeTouch.position.ReadValue().y : activeMouse.position.ReadValue().y;
            float distance = (y - dragStartY) / Mathf.Max(1f, levelCamera.pixelHeight);
            if (!lifts.IsDragging && Mathf.Abs(distance) >= 0.009f)
            {
                lifts.BeginDrag();
                State = GameState.Running;
            }

            if (lifts.IsDragging)
                lifts.DragTo(dragStartPosition + distance * (8.8f + (lifts.Top - 5) * 0.9f));

            if (!pressed)
                CancelPointer();
        }

        private bool TryArmPointer()
        {
            activeMouse = null;
            activeTouch = null;
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                foreach (TouchControl touch in touchscreen.touches)
                {
                    if (touch.press.wasPressedThisFrame)
                    {
                        activeTouch = touch;
                        break;
                    }
                }
            }

            if (activeTouch == null)
            {
                activeMouse = Mouse.current;
                if (activeMouse == null || !activeMouse.leftButton.wasPressedThisFrame)
                    return false;
            }

            Vector2 start = activeTouch != null ? activeTouch.startPosition.ReadValue() : activeMouse.position.ReadValue();
            if (hud.BlocksDrag(start))
                return false;

            pointerArmed = true;
            dragStartY = start.y;
            dragStartPosition = lifts.Position;
            return true;
        }

        private void CancelPointer()
        {
            pointerArmed = false;
            activeTouch = null;
            activeMouse = null;
            if (lifts.IsDragging)
                lifts.EndDrag();
        }

        private void TickDocking(float dt)
        {
            if (!IsDocking)
            {
                if (lifts.AtFloor && !pointerArmed)
                    StartDocking();
                return;
            }

            phaseTime += dt;
            switch (phase)
            {
                case DoorPhase.Opening:
                    SetActiveDoors(Mathf.SmoothStep(0f, 1f, phaseTime / tuning.DoorSeconds));
                    if (phaseTime >= tuning.DoorSeconds)
                        StartWalk();
                    break;
                case DoorPhase.Walking:
                    float duration = unloading ? 0.65f : 0.46f;
                    for (int i = 0; i < walkingCount; i++)
                        walking[i].Walk(Mathf.Clamp01(phaseTime / duration));
                    if (phaseTime >= duration)
                        FinishWalk();
                    break;
                case DoorPhase.Closing:
                    SetActiveDoors(1f - Mathf.SmoothStep(0f, 1f, phaseTime / tuning.DoorSeconds));
                    if (phaseTime >= tuning.DoorSeconds)
                    {
                        phase = DoorPhase.Closed;
                        if (Rescued == passengers.Length)
                            FinishMission();
                    }
                    break;
            }
        }

        private void StartDocking()
        {
            unloading = lifts.Floor == lifts.Top;
            walkingCount = 0;
            int blueSeats = lifts.Blue.Capacity - lifts.Blue.Occupants;
            int orangeSeats = lifts.Orange.Capacity - lifts.Orange.Occupants;
            foreach (PassengerController passenger in passengers)
            {
                if (passenger.Rescued)
                    continue;

                bool blueSide = passenger.Cabin == lifts.Blue;
                int cabinFloor = blueSide ? lifts.Floor : lifts.Top - lifts.Floor;
                int seats = blueSide ? blueSeats : orangeSeats;
                if (unloading ? !passenger.Onboard : passenger.Onboard || passenger.Floor != cabinFloor || seats <= 0)
                    continue;

                walking[walkingCount++] = passenger;
                if (blueSide)
                    blueSeats--;
                else
                    orangeSeats--;
            }

            if (walkingCount == 0)
                return;

            phaseTime = 0f;
            phase = DoorPhase.Opening;
        }

        private void StartWalk()
        {
            int blueSeat = unloading ? 0 : lifts.Blue.Occupants;
            int orangeSeat = unloading ? 0 : lifts.Orange.Occupants;
            for (int i = 0; i < walkingCount; i++)
            {
                PassengerController passenger = walking[i];
                LiftCabin cabin = passenger.Cabin;
                int slot = cabin == lifts.Blue ? blueSeat++ : orangeSeat++;
                passenger.BeginWalk(unloading ? cabin.Exit(slot) : cabin.Seat(slot));
            }

            phaseTime = 0f;
            phase = DoorPhase.Walking;
        }

        private void FinishWalk()
        {
            bool blueRescued = false;
            bool orangeRescued = false;
            for (int i = 0; i < walkingCount; i++)
            {
                PassengerController passenger = walking[i];
                if (unloading)
                {
                    passenger.FinishRescue();
                    Rescued++;
                    blueRescued |= passenger.Cabin == lifts.Blue;
                    orangeRescued |= passenger.Cabin == lifts.Orange;
                }
                else
                {
                    passenger.FinishBoarding();
                }
            }

            if (blueRescued)
                rescueEffects[0].Play();
            if (orangeRescued)
                rescueEffects[1].Play();

            phaseTime = 0f;
            phase = DoorPhase.Closing;
        }

        private void SetActiveDoors(float open)
        {
            for (int i = 0; i < walkingCount; i++)
                walking[i].Cabin.SetDoors(open);
        }
    }
}
