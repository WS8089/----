using System;
using UnityEngine;

namespace BearPi.TiltMaze
{
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour inputSource;
        [SerializeField] private LevelManager levels;
        [SerializeField] private CameraManager cameras;
        [SerializeField] private SkillManager skills;
        [SerializeField] private BallDamageSystem damage;
        [SerializeField] private TerrainController terrain;
        [SerializeField] private GameFeedback feedback;
        [SerializeField] private KeyboardInputSource keyboardInput;
        [SerializeField] private UdpInputSource udpInput;
        [SerializeField] private DualUdpInputSource dualUdpInput;
        [SerializeField, Min(0f)] private float readyDuration = 0.8f;
        [Header("Keyboard duel")]
        [SerializeField] private bool duelEnabled;
        [SerializeField] private bool preferMotionCoop = true;
        [SerializeField, Min(1f)] private float roundDuration = 90f;
        [SerializeField] private BallDriveController ballDrive;
        [Header("Co-op")]
        [SerializeField] private bool coopEnabled;

        private IMazeInputSource input;
        private float readyRemaining;
        private BearPiSoundLink soundLink;

        public event Action<GameState> StateChanged;
        public event Action<InputMode> InputModeChanged;
        public GameState State { get; private set; }
        public FailureReason Failure { get; private set; }
        public float Elapsed { get; private set; }
        public float ReadyRemaining => readyRemaining;
        public MazeInput LastInput { get; private set; }
        public InputMode CurrentInputMode { get; private set; }
        public UdpInputSource UdpSource => udpInput;
        public bool DuelEnabled => duelEnabled;
        public bool CoopEnabled => coopEnabled;
        public bool CoopAvailable => levels != null && levels.HasCoopLevels;
        public bool SoloAvailable => levels != null && levels.HasSoloLevels;
        public bool TwoPlayer => duelEnabled || coopEnabled;
        public bool MotionCoopAvailable => dualUdpInput != null ||
            (TwoPlayer && preferMotionCoop && udpInput != null);
        public float TimeRemaining => Mathf.Max(0f, roundDuration - Elapsed);
        public float RoundDuration => roundDuration;
        private int RequiredBoards => coopEnabled ? 2 : 1;

        /// <summary>
        /// Co-op always gets the dual-board adapter so the Motion (UDP) button
        /// is available before the two boards connect.
        /// </summary>
        private void EnsureDualInput()
        {
            if (dualUdpInput != null || !preferMotionCoop || udpInput == null) return;
            dualUdpInput = gameObject.AddComponent<DualUdpInputSource>();
            dualUdpInput.Initialize(udpInput);
        }

        private void Start()
        {
            if (keyboardInput == null) keyboardInput = GetComponent<KeyboardInputSource>();
            if (udpInput == null) udpInput = GetComponent<UdpInputSource>();
            if (ballDrive == null) ballDrive = levels.Ball.GetComponent<BallDriveController>();
            if (ballDrive == null) ballDrive = levels.Ball.gameObject.AddComponent<BallDriveController>();

            if (!levels.SetMode(coopEnabled)) coopEnabled = levels.CoopMode;

            EnsureDualInput();

            keyboardInput?.ConfigureDuel(TwoPlayer);
            if (TwoPlayer && inputSource is not MockInputSource)
            {
                bool motionReady = dualUdpInput != null && udpInput != null &&
                                   udpInput.FreshDeviceCount >= RequiredBoards;
                inputSource = motionReady ? dualUdpInput : keyboardInput;
            }

            input = (IMazeInputSource)inputSource;
            if (input == null) input = keyboardInput;
            CurrentInputMode = input is UdpInputSource or DualUdpInputSource
                ? InputMode.Motion
                : InputMode.Keyboard;
            if (udpInput != null) udpInput.Active = CurrentInputMode == InputMode.Motion;
            Debug.Log($"[TiltMaze] input mode -> {CurrentInputMode}");

            soundLink = FindFirstObjectByType<BearPiSoundLink>();
            if (soundLink == null)
            {
                soundLink = gameObject.AddComponent<BearPiSoundLink>();
                Debug.Log("[SOUND] BearPiSoundLink added (broadcast 255.255.255.255:9997)");
            }

            levels.GoalReached += Complete;
            damage.Depleted += OnDepleted;
            levels.Select(0);
            SetState(GameState.MainMenu);
        }

        /// <summary>
        /// Swaps the active input adapter. Returns false when the requested
        /// adapter is not present on the GameManager object.
        /// </summary>
        public bool SetInputMode(InputMode mode)
        {
            if (TwoPlayer && mode == InputMode.Motion) EnsureDualInput();
            if (TwoPlayer && mode == InputMode.Motion &&
                (dualUdpInput == null || udpInput == null ||
                 udpInput.FreshDeviceCount < RequiredBoards))
            {
                return false;
            }

            if (mode == InputMode.Motion)
            {
                if (TwoPlayer && dualUdpInput != null)
                {
                    inputSource = dualUdpInput;
                    input = dualUdpInput;
                }
                else
                {
                    if (udpInput == null) udpInput = GetComponent<UdpInputSource>();
                    if (udpInput == null) return false;
                    inputSource = udpInput;
                    input = udpInput;
                }
            }
            else
            {
                if (keyboardInput == null) keyboardInput = GetComponent<KeyboardInputSource>();
                if (keyboardInput == null) return false;
                inputSource = keyboardInput;
                input = keyboardInput;
            }

            CurrentInputMode = mode;
            if (udpInput != null) udpInput.Active = mode == InputMode.Motion;
            Debug.Log($"[TiltMaze] input mode -> {mode}");
            InputModeChanged?.Invoke(mode);
            return true;
        }

        public void SetDuelEnabled(bool enabled)
        {
            if (coopEnabled || CoopAvailable) return;
            if (State != GameState.MainMenu || (enabled && ballDrive == null)) return;
            duelEnabled = enabled;

            if (enabled && preferMotionCoop && dualUdpInput == null && udpInput != null)
            {
                dualUdpInput = gameObject.AddComponent<DualUdpInputSource>();
                dualUdpInput.Initialize(udpInput);
            }

            keyboardInput.ConfigureDuel(enabled);
            bool motionReady = enabled && dualUdpInput != null && udpInput != null &&
                               udpInput.FreshDeviceCount >= 1;
            SetInputMode(motionReady ? InputMode.Motion : InputMode.Keyboard);
            ballDrive?.StopDrive();
            SetState(GameState.MainMenu);
        }

        /// <summary>Switches between the two-player co-op pack and the solo tilt pack.</summary>
        public void SetCoopEnabled(bool enabled)
        {
            if (State != GameState.MainMenu) return;
            if (enabled == coopEnabled) return;
            if (enabled && !CoopAvailable) return;
            if (!enabled && !SoloAvailable) return;

            coopEnabled = enabled;
            if (!enabled) duelEnabled = false;

            if (enabled && preferMotionCoop && dualUdpInput == null && udpInput != null)
            {
                dualUdpInput = gameObject.AddComponent<DualUdpInputSource>();
                dualUdpInput.Initialize(udpInput);
            }

            keyboardInput.ConfigureDuel(TwoPlayer);
            bool motionReady = enabled
                ? dualUdpInput != null && udpInput != null &&
                  udpInput.FreshDeviceCount >= RequiredBoards
                : udpInput != null && udpInput.FreshDeviceCount >= 1;
            // Keep an explicitly injected test input adapter alive.
            if (inputSource is not MockInputSource)
                SetInputMode(motionReady ? InputMode.Motion : InputMode.Keyboard);
            ballDrive?.StopDrive();

            if (!levels.SetMode(coopEnabled))
            {
                coopEnabled = levels.CoopMode;
                keyboardInput.ConfigureDuel(TwoPlayer);
            }

            SetState(GameState.MainMenu);
        }

        public void SwapRolesAndRetry()
        {
            if (!duelEnabled || State is not (GameState.Failed or GameState.Completed)) return;
            keyboardInput.SwapRoles();
            Begin(levels.Index);
        }

        private void OnDestroy()
        {
            if (levels != null) levels.GoalReached -= Complete;
            if (damage != null) damage.Depleted -= OnDepleted;
            if (State == GameState.Paused) Time.timeScale = 1f;
        }

        private void Update()
        {
            LastInput = input.Read();
            if ((LastInput.Button & MazeButton.Pause) != 0)
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused) Resume();
                return;
            }

            if (State == GameState.Ready)
            {
                readyRemaining -= Time.deltaTime;
                if (readyRemaining <= 0f)
                {
                    levels.Ball.SetActivePhysics(true);
                    levels.Current.Tilt.AcceptingTilt = true;
                    SetState(GameState.Playing);
                }
                return;
            }

            if (State != GameState.Playing) return;

            Elapsed += Time.deltaTime;
            if (duelEnabled && TimeRemaining <= 0f)
            {
                Elapsed = roundDuration;
                Fail(FailureReason.TimeExpired);
                return;
            }
            skills.Handle(LastInput.Gesture);
            var tilt = levels.Current.Tilt;
            if (TwoPlayer) ballDrive.SetDrive(LastInput.BallMovement, tilt.Body.rotation * Vector3.up);
            tilt.SetAttitude(LastInput);
            if ((LastInput.Button & MazeButton.Calibrate) != 0) tilt.Calibrate(LastInput);
            if ((LastInput.Button & MazeButton.Camera) != 0) cameras.Cycle();

            if (levels.Ball.Body.position.y < levels.Current.FallY)
                Fail(FailureReason.FellOffBoard);
        }

        public void StartGame() => Begin(0);
        public void StartAt(int index) => Begin(index);
        public void Retry() => Begin(levels.Index);

        public void NextOrRetry()
        {
            if (State == GameState.Completed)
                Begin(levels.HasNext ? levels.Index + 1 : levels.Index);
        }

        public void Pause()
        {
            if (State == GameState.Playing) SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State == GameState.Paused) SetState(GameState.Playing);
        }

        public void ReturnToMenu()
        {
            ballDrive?.StopDrive();
            levels.Select(0);
            skills.ResetSkills();
            damage.ResetDurability();
            terrain.ResetTerrain();
            cameras.ResetView();
            SetState(GameState.MainMenu);
        }

        public void Quit() => Application.Quit();

        private void Begin(int index)
        {
            ballDrive?.StopDrive();
            levels.Select(index);
            damage.ResetDurability();
            skills.ResetSkills();
            terrain.ResetTerrain();
            cameras.ResetView();
            Elapsed = 0f;
            Failure = FailureReason.None;
            readyRemaining = readyDuration;
            SetState(GameState.Ready);
        }

        private void OnDepleted() => Fail(FailureReason.DurabilityDepleted);

        private void Fail(FailureReason reason)
        {
            if (State != GameState.Playing) return;
            Failure = reason;
            StopRun(GameState.Failed);
        }

        private void Complete()
        {
            if (State == GameState.Playing) StopRun(GameState.Completed);
        }

        private void StopRun(GameState outcome)
        {
            ballDrive?.StopDrive();
            levels.Ball.SetActivePhysics(false);
            levels.Current.Tilt.AcceptingTilt = false;
            skills.StopSkills();
            SetState(outcome);
            if (soundLink != null)
            {
                if (outcome == GameState.Completed) soundLink.SendWorldClear();
                else soundLink.SendDeath();
            }
            feedback.Publish(outcome == GameState.Completed ? FeedbackKind.Completed : FeedbackKind.Failed,
                levels.Ball.Body.position);
        }

        private void OnDisable() => ballDrive?.StopDrive();

        private void SetState(GameState next)
        {
            State = next;
            cameras.MenuFraming = next == GameState.MainMenu;
            Time.timeScale = next == GameState.Paused ? 0f : 1f;
            StateChanged?.Invoke(next);
        }
    }
}
