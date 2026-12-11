using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BearPi.TiltMaze
{
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class MazeHud : MonoBehaviour
    {
        [SerializeField] private GameManager game;
        [SerializeField] private LevelManager levels;
        [SerializeField] private CameraManager cameras;
        [SerializeField] private KeyboardInputSource bindings;
        [SerializeField] private BallDamageSystem damage;
        [SerializeField] private SkillManager skills;
        [SerializeField] private TerrainController terrain;
        [Header("Menu tilt navigation")]
        [SerializeField, Min(1f)] private float navTiltEnter = 10f;
        [SerializeField, Min(0.5f)] private float navTiltRelease = 4f;
        [SerializeField, Min(0.1f)] private float navRepeatDelay = 0.7f;
        [SerializeField, Min(0.1f)] private float navRepeatInterval = 0.6f;
        [Tooltip("Only flips menu navigation; gameplay tilt is unaffected.")]
        [SerializeField] private bool navInvert = true;

        private VisualElement shell;
        private VisualElement debugCard;
        private VisualElement durabilityFill;
        private Label durability;
        private Label elapsed;
        private Label cameraLabel;
        private Label terrainLabel;
        private Label brakeLabel;
        private Label shieldLabel;
        private Label debugLabel;
        private Button keyboardButton;
        private Button motionButton;
        private Label inputStatus;
        private Label deviceToast;
        private float toastUntil;
        private float nextRefresh;
        private VisualElement levelSelect;
        private VisualElement levelButtons;
        private bool levelSelectOpen;

        private readonly List<(Button button, Action action)> navItems = new();
        private int navIndex;
        private int navDir;
        private float navHold;

        private void Start()
        {
            shell = GetComponent<UIDocument>().rootVisualElement.Q("shell");
            debugCard = shell.Q("debug-card");
            durabilityFill = shell.Q("durability-fill");
            durability = shell.Q<Label>("durability");
            elapsed = shell.Q<Label>("time");
            cameraLabel = shell.Q<Label>("camera");
            terrainLabel = shell.Q<Label>("surface");
            brakeLabel = shell.Q<Label>("brake");
            shieldLabel = shell.Q<Label>("shield");
            debugLabel = shell.Q<Label>("debug");
            keyboardButton = shell.Q<Button>("input-keyboard");
            motionButton = shell.Q<Button>("input-motion");
            inputStatus = shell.Q<Label>("input-status");
            deviceToast = shell.Q<Label>("device-toast");
            levelSelect = shell.Q("level-select");
            levelButtons = shell.Q("level-buttons");
            shell.Q<Button>("levels").clicked += ToggleLevelSelect;
            shell.Q<Button>("level-back").clicked += CloseLevelSelect;
            BuildLevelButtons();
            if (game.UdpSource != null)
            {
                game.UdpSource.DeviceConnectionChanged += OnDeviceConnectionChanged;
                foreach (UdpInputSource.DeviceState dev in game.UdpSource.SnapshotDevices())
                {
                    if (dev.Online)
                    {
                        OnDeviceConnectionChanged(dev.DeviceId, true, dev.ReportedRole);
                    }
                }
            }
            shell.Q<Label>("controls").text =
                $"{bindings.MoveKeys}  Tilt   ·   {bindings.CameraKey}  View   ·   {bindings.CalibrateKey}  Center";
            shell.Q<Label>("menu-controls").text = $"{bindings.MoveKeys}  Tilt   ·   {bindings.CameraKey}  Change view";
            shell.Q<Label>("brake-label").text = $"{bindings.BrakeKey.ToUpperInvariant()}  BRAKE";
            shell.Q<Label>("shield-label").text = $"{bindings.ShieldKey.ToUpperInvariant()}  SHIELD";
            shell.Q<Button>("pause").text = $"Pause  {bindings.PauseKey}";
            shell.Q<Button>("start").clicked += game.StartGame;
            shell.Q<Button>("exit").clicked += game.Quit;
            shell.Q<Button>("pause").clicked += game.Pause;
            shell.Q<Button>("resume").clicked += game.Resume;
            shell.Q<Button>("retry").clicked += Retry;
            shell.Q<Button>("menu-back").clicked += game.ReturnToMenu;
            shell.Q<Button>("debug-toggle").clicked += ToggleDiagnostics;
            shell.Q<Button>("game-mode").clicked += () => game.SetDuelEnabled(!game.DuelEnabled);
            shell.Q<Button>("coop-mode").clicked += () => game.SetCoopEnabled(!game.CoopEnabled);
            shell.Q<Button>("swap-roles").clicked += game.SwapRolesAndRetry;
            keyboardButton.clicked += OnKeyboardClicked;
            motionButton.clicked += OnMotionClicked;
            game.InputModeChanged += OnInputModeChanged;
            shell.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            game.StateChanged += ShowState;
            levels.ModeChanged += OnLevelModeChanged;
            damage.DurabilityChanged += ShowDurability;
            ShowDurability(damage.Durability, damage.Maximum);
            ShowState(game.State);
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= ShowState;
                game.InputModeChanged -= OnInputModeChanged;
                if (game.UdpSource != null)
                {
                    game.UdpSource.DeviceConnectionChanged -= OnDeviceConnectionChanged;
                }
            }
            if (damage != null) damage.DurabilityChanged -= ShowDurability;
            if (levels != null) levels.ModeChanged -= OnLevelModeChanged;
        }

        private void OnLevelModeChanged()
        {
            BuildLevelButtons();
            ShowState(game.State);
        }

        private void OnDeviceConnectionChanged(uint deviceId, bool connected, byte role)
        {
            if (deviceToast == null || game.UdpSource == null)
            {
                return;
            }

            string name = deviceId == game.UdpSource.MazeDeviceId
                ? "Device 1"
                : deviceId == game.UdpSource.BallDeviceId
                    ? "Device 2"
                    : $"Device 0x{deviceId:X8}";
            string suffix = role == 1 ? " (master)" : role == 2 ? " (guest)" : string.Empty;

            deviceToast.text = connected
                ? $"{name} connected{suffix}"
                : $"{name} disconnected";
            deviceToast.EnableInClassList("toast-error", !connected);
            deviceToast.RemoveFromClassList("hidden");
            toastUntil = Time.unscaledTime + 2.5f;
        }

        private void OnKeyboardClicked()
        {
            if (!game.SetInputMode(InputMode.Keyboard) && inputStatus != null)
            {
                inputStatus.text = "Keyboard source missing";
            }
        }

        private void OnMotionClicked()
        {
            if (!game.SetInputMode(InputMode.Motion) && inputStatus != null)
            {
                inputStatus.text = game.TwoPlayer
                    ? "Connect two boards first"
                    : "UDP source missing";
            }
        }

        private void OnInputModeChanged(InputMode mode) => RefreshInputMode();

        private void RefreshInputMode()
        {
            if (keyboardButton == null || motionButton == null || inputStatus == null)
            {
                return;
            }

            bool keyboard = game.CurrentInputMode == InputMode.Keyboard;
            bool duel = game.DuelEnabled;
            bool coop = game.CoopEnabled;
            bool motionCoop = (duel || coop) && game.MotionCoopAvailable && !keyboard;
            shell.Q<Label>("timer-caption").text = duel ? "TIME LEFT" : "TIME";
            motionButton.SetEnabled(!game.TwoPlayer || game.MotionCoopAvailable);
            motionButton.text = coop ? "Motion (2 boards)" : "Motion (UDP)";
            shell.Q<Button>("game-mode").text = coop
                ? "Mode: Co-op"
                : !duel ? "Mode: Solo tilt"
                : motionCoop ? "Mode: Motion co-op" : "Mode: Keyboard duel";
            shell.Q<Button>("coop-mode").text = coop ? "Mode: Co-op" : "Mode: Solo";
            shell.Q<Label>("menu-description").text = coop
                ? "Two boards, one goal. Board A tilts the maze, board B drives the ball. No timer."
                : duel
                    ? $"Ball vs maze. Reach the goal in {game.RoundDuration:0} seconds. The maze wins if time or durability runs out, or the ball falls."
                    : "Tilt the board and guide the ball to the mint-green goal.";
            keyboardButton.EnableInClassList("selected", keyboard);
            motionButton.EnableInClassList("selected", !keyboard);

            shell.Q<Label>("controls").text = keyboard
                ? $"{bindings.MoveKeys}  Tilt   ·   {bindings.CameraKey}  View   ·   {bindings.CalibrateKey}  Center"
                : $"Tilt board  ·   {bindings.CameraKey}  View   ·   {bindings.CalibrateKey}  Center";
            shell.Q<Label>("menu-controls").text = keyboard
                ? $"{bindings.MoveKeys}  Tilt   ·   {bindings.CameraKey}  Change view"
                : "Tilt the BearPi board to steer";

            if (coop)
            {
                if (motionCoop)
                {
                    shell.Q<Label>("menu-controls").text =
                        "Board A tilts maze   ·   Board B drives ball";
                    shell.Q<Label>("controls").text =
                        "A: tilt maze  ·  B: drive ball  ·  V view  ·  R center";
                    UdpInputSource source = game.UdpSource;
                    inputStatus.text = source == null
                        ? "UDP source missing"
                        : source.FreshDeviceCount >= 2
                            ? $"{source.FreshDeviceCount} boards   ·   ready"
                            : $"{source.FreshDeviceCount} boards   ·   waiting for two players";
                }
                else
                {
                    string roles = $"Ball: {bindings.BallKeys}   /   Maze: {bindings.TiltKeys}";
                    shell.Q<Label>("menu-controls").text = roles;
                    shell.Q<Label>("controls").text =
                        $"Ball {bindings.BallKeys}  ·  Maze {bindings.TiltKeys}  ·  V view";
                    inputStatus.text = "WASD drives the ball · arrows tilt · or connect two boards and choose Motion (2 boards)";
                }
                return;
            }

            if (duel)
            {
                if (motionCoop)
                {
                    shell.Q<Label>("menu-controls").text =
                        "Board A tilts maze   ·   Board B drives ball";
                    shell.Q<Label>("controls").text =
                        "A: tilt maze  ·  B: drive ball  ·  F1 confirm  ·  F2 back/exit";
                    shell.Q<Label>("duel-roles").text =
                        "Board A = maze   /   Board B = ball";
                    UdpInputSource source = game.UdpSource;
                    inputStatus.text = source == null
                        ? "UDP source missing"
                        : $"{source.FreshDeviceCount} boards   ·   " +
                          (source.MasterDeviceId != 0 ? "master ready" : "waiting for master");
                    return;
                }

                string roles = $"Ball: {bindings.BallKeys}   /   Maze: {bindings.TiltKeys}";
                shell.Q<Label>("menu-controls").text = roles;
                shell.Q<Label>("controls").text = $"Ball {bindings.BallKeys}  ·  Maze {bindings.TiltKeys}";
                shell.Q<Label>("duel-roles").text = "Ball reaches goal  /  Maze stops ball";
                inputStatus.text = $"Ball skills: {bindings.BrakeKey} brake / {bindings.ShieldKey} shield";
                return;
            }

            if (keyboard)
            {
                inputStatus.text = $"{bindings.MoveKeys}  Tilt   ·   {bindings.CalibrateKey}  Center";
                return;
            }

            UdpInputSource udp = game.UdpSource;
            if (udp == null)
            {
                inputStatus.text = "UDP source missing";
                return;
            }
            if (!string.IsNullOrEmpty(udp.LastError))
            {
                inputStatus.text = $"UDP error: {udp.LastError}";
                return;
            }

            inputStatus.text = udp.IsConnected
                ? $"Board connected  ·  {udp.Packets} packets"
                : "Waiting for board...";
        }

        /// <summary>
        /// Tilt up/down moves the highlight, F1 confirms, F2 goes back.
        /// Active only outside Playing/Ready so it never fights the maze.
        /// </summary>
        private void HandleMenuNavigation()
        {
            if (game == null)
            {
                return;
            }

            if (game.State == GameState.Playing)
            {
                MazeButton playing = game.LastInput.Button;
                if ((playing & MazeButton.Exit) != 0)
                {
                    game.ReturnToMenu();
                    return;
                }
                if ((playing & MazeButton.Back) != 0)
                {
                    game.Pause();
                }
                return;
            }

            if (game.State == GameState.Ready || navItems.Count == 0)
            {
                return;
            }

            float pitch = game.LastInput.MenuPitch;
            int direction = 0;
            int sign = navInvert ? -1 : 1;

            if (pitch > navTiltEnter)
            {
                direction = sign;
            }
            else if (pitch < -navTiltEnter)
            {
                direction = -sign;
            }

            if (direction == 0)
            {
                /* 回到中立区才允许下一次方向切换 */
                if (Mathf.Abs(pitch) < navTiltRelease)
                {
                    navDir = 0;
                    navHold = 0f;
                }
            }
            else if (direction != navDir)
            {
                navDir = direction;
                MoveSelection(direction);
                navHold = navRepeatDelay;
            }
            else
            {
                /* 持续同一方向倾斜时，按固定间隔缓慢重复 */
                navHold -= Time.unscaledDeltaTime;
                if (navHold <= 0f)
                {
                    MoveSelection(direction);
                    navHold = navRepeatInterval;
                }
            }

            MazeButton buttons = game.LastInput.Button;
            if ((buttons & MazeButton.Confirm) != 0)
            {
                ActivateSelection();
            }
            if ((buttons & MazeButton.Back) != 0)
            {
                BackOut();
            }
            else if ((buttons & MazeButton.Exit) != 0)
            {
                BackOut();
            }
        }

        private void RebuildNavigation(GameState state)
        {
            ClearNavigationHighlight();
            navItems.Clear();
            navIndex = 0;
            navDir = 0;
            navHold = 0f;

            if (state == GameState.MainMenu && levelSelectOpen)
            {
                for (int i = 0; i < levels.Count; i++)
                {
                    int index = i;
                    AddNav($"level-{i + 1:00}", () => StartLevel(index));
                }
                AddNav("level-back", CloseLevelSelect);
                HighlightNavigation();
                return;
            }

            if (state == GameState.MainMenu)
            {
                if (game.CoopAvailable)
                {
                    AddNav("coop-mode", () => game.SetCoopEnabled(!game.CoopEnabled));
                }
                else
                {
                    AddNav("game-mode", () => game.SetDuelEnabled(!game.DuelEnabled));
                }
                if (!game.DuelEnabled)
                {
                    AddNav("input-keyboard", () => game.SetInputMode(InputMode.Keyboard));
                    AddNav("input-motion", () => game.SetInputMode(InputMode.Motion));
                }
                AddNav("levels", ToggleLevelSelect);
                AddNav("start", game.StartGame);
                AddNav("exit", game.Quit);
            }
            else if (state == GameState.Paused)
            {
                AddNav("resume", game.Resume);
                AddNav("retry", Retry);
                AddNav("menu-back", game.ReturnToMenu);
            }
            else if (state is GameState.Completed or GameState.Failed)
            {
                AddNav("retry", Retry);
                if (game.DuelEnabled && game.CurrentInputMode == InputMode.Keyboard)
                {
                    AddNav("swap-roles", game.SwapRolesAndRetry);
                }
                AddNav("menu-back", game.ReturnToMenu);
            }

            HighlightNavigation();
        }

        private void AddNav(string buttonName, Action action)
        {
            Button button = shell.Q<Button>(buttonName);
            if (button != null)
            {
                navItems.Add((button, action));
            }
        }

        private void MoveSelection(int direction)
        {
            navIndex = (navIndex + direction + navItems.Count) % navItems.Count;
            HighlightNavigation();
        }

        private void ActivateSelection()
        {
            if (navIndex >= 0 && navIndex < navItems.Count)
            {
                navItems[navIndex].action?.Invoke();
            }
        }

        private void BackOut()
        {
            if (levelSelectOpen)
            {
                CloseLevelSelect();
                return;
            }

            if (game.State == GameState.MainMenu)
            {
                game.Quit();
            }
            else
            {
                game.ReturnToMenu();
            }
        }

        private void HighlightNavigation()
        {
            for (int i = 0; i < navItems.Count; i++)
            {
                navItems[i].button.EnableInClassList("nav-selected", i == navIndex);
            }
        }

        private void ClearNavigationHighlight()
        {
            foreach (Button button in shell.Query<Button>(className: "nav-selected").ToList())
            {
                button.RemoveFromClassList("nav-selected");
            }
        }

        private void OnGeometryChanged(GeometryChangedEvent change)
        {
            bool narrow = change.newRect.width < 830f;
            shell.EnableInClassList("narrow", narrow);
            shell.Q<Button>("debug-toggle").text = narrow ? "Info" : "Input diagnostics";
        }

        private void BuildLevelButtons()
        {
            if (levelButtons == null) return;
            levelButtons.Clear();
            for (int i = 0; i < levels.Count; i++)
            {
                int index = i;
                var button = new Button(() => StartLevel(index))
                {
                    name = $"level-{i + 1:00}",
                    text = $"{i + 1:00}  {levels.TitleAt(i)}"
                };
                button.AddToClassList("action");
                button.AddToClassList("secondary");
                button.AddToClassList("level-button");
                levelButtons.Add(button);
            }
        }

        private void ToggleLevelSelect()
        {
            if (game.State != GameState.MainMenu) return;
            levelSelectOpen = !levelSelectOpen;
            if (levelSelect != null)
                levelSelect.EnableInClassList("hidden", !levelSelectOpen);
            RebuildNavigation(game.State);
        }

        private void CloseLevelSelect()
        {
            levelSelectOpen = false;
            if (levelSelect != null) levelSelect.AddToClassList("hidden");
            if (game != null && game.State == GameState.MainMenu)
                RebuildNavigation(game.State);
        }

        private void StartLevel(int index)
        {
            levelSelectOpen = false;
            if (levelSelect != null) levelSelect.AddToClassList("hidden");
            game.StartAt(index);
        }

        private void ToggleDiagnostics()
        {
            debugCard.ToggleInClassList("hidden");
            shell.Q<Button>("debug-toggle").Blur();
            Refresh();
        }

        private void Retry()
        {
            if (game.State == GameState.Completed) game.NextOrRetry();
            else game.Retry();
        }

        private void ShowState(GameState state)
        {
            bool menu = state == GameState.MainMenu;
            bool result = state is GameState.Paused or GameState.Completed or GameState.Failed;
            if (state != GameState.MainMenu && levelSelectOpen)
            {
                levelSelectOpen = false;
                if (levelSelect != null) levelSelect.AddToClassList("hidden");
            }
            string level = $"{levels.Index + 1:00}  /  {levels.Current.Title}";
            Visible("menu", menu);
            Visible("hud", !menu);
            Visible("pause", state == GameState.Playing);
            Visible("ready", state == GameState.Ready);
            Visible("duel-roles", game.DuelEnabled);
            Visible("swap-roles", game.DuelEnabled &&
                game.CurrentInputMode == InputMode.Keyboard &&
                (state is GameState.Failed or GameState.Completed));
            Visible("input-picker", !game.DuelEnabled);
            Visible("scrim", result);
            Visible("coop-mode", game.CoopAvailable);
            Visible("game-mode", !game.CoopAvailable);
            shell.Q<Label>("menu-level").text = level;
            shell.Q<Label>("hud-level").text = game.CoopEnabled
                ? $"{level}  ·  CO-OP"
                : game.DuelEnabled ? "BALL vs MAZE" : $"{level}  ·  SOLO";
            shell.Q<Label>("ready").text = game.DuelEnabled ? "Both players ready?"
                : game.CoopEnabled ? "Two boards ready?" : "Get ready";

            if (result)
            {
                shell.Q<Label>("result-level").text = level;
                shell.Q<Label>("result-title").text = state switch
                {
                    GameState.Paused => "Paused",
                    GameState.Completed when game.DuelEnabled => "Ball wins",
                    GameState.Failed when game.DuelEnabled => "Maze wins",
                    GameState.Completed => "Maze cleared",
                    _ => "Run ended"
                };
                shell.Q<Label>("result-details").text = state switch
                {
                    GameState.Completed => $"{FormatTime(game.Elapsed)}   ·   {damage.Durability:0} durability left",
                    GameState.Failed when game.Failure == FailureReason.FellOffBoard => "The ball fell off the platform.",
                    GameState.Failed when game.Failure == FailureReason.TimeExpired => "Time is up. The maze held the ball back.",
                    GameState.Failed => "The ball ran out of durability.",
                    _ => $"{FormatTime(game.Elapsed)}   ·   {damage.Durability:0} durability left"
                };
                bool paused = state == GameState.Paused;
                Visible("resume", paused);
                var retry = shell.Q<Button>("retry");
                retry.EnableInClassList("primary", !paused);
                retry.EnableInClassList("secondary", paused);
                retry.text = paused ? "Restart level" :
                    state == GameState.Completed && levels.HasNext ? "Next level" : "Retry";
            }

            Refresh();

            RebuildNavigation(state);
        }

        private void Visible(string name, bool visible) => shell.Q(name).EnableInClassList("hidden", !visible);

        private void ShowDurability(float value, float maximum)
        {
            durability.text = $"{Mathf.CeilToInt(value)} / {maximum:0}";
            float ratio = value / maximum;
            durabilityFill.style.width = Length.Percent(ratio * 100f);
            durabilityFill.EnableInClassList("low", ratio < 0.28f);
        }

        private void Update()
        {
            HandleMenuNavigation();

            if (deviceToast != null && !deviceToast.ClassListContains("hidden") &&
                Time.unscaledTime > toastUntil)
            {
                deviceToast.AddToClassList("hidden");
            }

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.08f;
            Refresh();
        }

        private void Refresh()
        {
            RefreshInputMode();
            elapsed.text = FormatTime(game.DuelEnabled ? game.TimeRemaining : game.Elapsed);
            cameraLabel.text = cameras.Mode.ToString();
            terrainLabel.text = terrain.Current switch
            {
                TerrainKind.Ice => "Ice  ·  Low grip",
                TerrainKind.Water => "Water  ·  Slows the ball",
                TerrainKind.Wet => "Wet  ·  Reduced stability",
                _ => "Slate"
            };
            brakeLabel.text = SkillStatus(skills.BrakeRemaining, skills.BrakeRecharge);
            shieldLabel.text = SkillStatus(skills.ShieldRemaining, skills.ShieldRecharge);

            if (debugCard.ClassListContains("hidden")) return;
            var sample = game.LastInput;
            var angles = levels.Current.Tilt.CurrentAngles;
            debugLabel.text = $"{sample.ConnectionStatus}\nRoll  {sample.Roll:+0.0;-0.0;0.0}°  ·  Pitch  {sample.Pitch:+0.0;-0.0;0.0}°" +
                $"\nPlatform X  {angles.y:+0.0;-0.0;0.0}°  /  Z  {-angles.x:+0.0;-0.0;0.0}°";
            if (game.DuelEnabled) debugLabel.text += $"\nBall input {sample.BallMovement.x:0.0}, {sample.BallMovement.y:0.0}";
        }

        private static string SkillStatus(float active, float recharge)
        {
            if (active > 0f) return $"Active {active:0.0}s";
            return recharge > 0f ? $"{recharge:0.0}s" : "Ready";
        }

        private static string FormatTime(float seconds) =>
            $"{(int)seconds / 60:00}:{(int)seconds % 60:00}.{(int)(seconds * 10f) % 10}";
    }
}
