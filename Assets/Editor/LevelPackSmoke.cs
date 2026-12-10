using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace BearPi.TiltMaze.Editor
{
    /// <summary>
    /// Play-mode smoke test for the co-op level pack. It tests the first
    /// gadget of each level (wall or crate + plate + door), then teleports the
    /// ball to the goal to verify the five-level flow, and exits.
    /// </summary>
    internal static class LevelPackSmoke
    {
        private const string Running = "LevelPack.Smoke.Running";
        private static double deadline;
        private static GameManager game;
        private static LevelManager levels;
        private static BallController ball;
        private static MockInputSource mock;
        private static TiltBlock block;
        private static PressurePlate plate;
        private static PanelDoor door;
        private static float waitUntil;
        private static int step;
        private static int index;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/TiltMazeCoop.unity");
            var manager = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var serialized = new SerializedObject(manager);
            serialized.FindProperty("inputSource").objectReferenceValue =
                manager.GetComponent<MockInputSource>();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void OnReload()
        {
            if (!SessionState.GetBool(Running, false)) return;
            deadline = EditorApplication.timeSinceStartup + 240;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                Check(EditorApplication.timeSinceStartup < deadline, "Timed out.");
                if (!EditorApplication.isPlaying) return;

                if (step == 0 && Time.time > 0.2f)
                {
                    game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
                    levels = UnityEngine.Object.FindAnyObjectByType<LevelManager>();
                    ball = UnityEngine.Object.FindAnyObjectByType<BallController>();
                    mock = UnityEngine.Object.FindAnyObjectByType<MockInputSource>();
                    Check(game != null && levels != null && ball != null && mock != null,
                        "Scene references are missing.");
                    Check(game.CoopEnabled && !game.DuelEnabled, "Scene is not in co-op mode.");
                    Check(game.MotionCoopAvailable, "Co-op Motion (UDP) is unavailable.");
                    Check(levels.Count == 5, $"Expected 5 levels, got {levels.Count}.");
                    Check(game.State == GameState.MainMenu, "Scene did not start at the main menu.");
                    var document = UnityEngine.Object.FindAnyObjectByType<UIDocument>();
                    var levelButtons = document != null
                        ? document.rootVisualElement.Q("level-buttons")
                        : null;
                    Check(levelButtons != null && levelButtons.childCount == levels.Count,
                        "Level select buttons were not built.");
                    game.SetCoopEnabled(false);
                    Check(!game.CoopEnabled && !levels.CoopMode && levels.Count == 3,
                        "Solo mode did not expose the three solo levels.");
                    Check(levelButtons.childCount == 3,
                        "Level select did not rebuild for solo mode.");
                    game.SetCoopEnabled(true);
                    Check(game.CoopEnabled && levels.CoopMode && levels.Count == 5,
                        "Co-op mode did not restore the five co-op levels.");
                    Check(levelButtons.childCount == 5,
                        "Level select did not rebuild for co-op mode.");
                    game.StartAt(0);
                    step = 1;
                    return;
                }

                if (step == 1 && game.State == GameState.Playing)
                {
                    Check(levels.Index == index, $"Expected level {index}, got {levels.Index}.");
                    var rig = levels.Current.Gadgets;
                    Check(rig != null && rig.Blocks != null && rig.Blocks.Length > 0,
                        $"Level {index + 1} has no gadgets.");
                    block = rig.Blocks[0];
                    Check(block != null, "First gadget is missing.");
                    plate = null;
                    door = null;
                    if (rig.Plates != null)
                    {
                        foreach (var candidate in rig.Plates)
                        {
                            if (candidate != null && candidate.Target == block)
                            {
                                plate = candidate;
                                door = candidate.Door;
                                break;
                            }
                        }
                    }

                    // Keep the ball still while the board is tilted.
                    ball.SetActivePhysics(false);
                    mock.SetMovement(Vector2.zero);
                    var axis = block.Axis;
                    float roll = 0f;
                    float pitch = 0f;
                    if (Mathf.Abs(axis.z) >= Mathf.Abs(axis.x))
                        pitch = axis.z > 0f ? 13f : -13f;
                    else
                        roll = axis.x > 0f ? 13f : -13f;
                    mock.SetAttitude(roll, pitch);

                    waitUntil = Time.time + 3.8f;
                    step = 2;
                    return;
                }

                if (step == 2 && Time.time >= waitUntil)
                {
                    Check(block.Offset > 1.3f,
                        $"First gadget did not reach the end: offset {block.Offset:F2}.");
                    if (plate != null)
                    {
                        Check(plate.Pressed, "Plate did not register the crate.");
                        Check(door != null && door.Openness > 0.85f,
                            $"Door did not open: {(door != null ? door.Openness : -1f):F2}.");
                    }

                    mock.SetAttitude(0f, 0f);
                    waitUntil = Time.time + 2.8f;
                    step = 3;
                    return;
                }

                if (step == 3 && Time.time >= waitUntil)
                {
                    if (block.Spring)
                    {
                        Check(block.Offset < 0.9f,
                            $"Spring gadget did not return: offset {block.Offset:F2}.");
                    }
                    if (plate != null)
                    {
                        Check(!plate.Pressed, "Plate stayed pressed after release.");
                        Check(door != null && door.Openness < 0.25f,
                            $"Door stayed open: {(door != null ? door.Openness : -1f):F2}.");
                    }

                    // Reset the level, then verify the goal flow.
                    game.Retry();
                    step = 4;
                    return;
                }

                if (step == 4 && game.State == GameState.Playing)
                {
                    ball.SetActivePhysics(true);
                    ball.Body.linearVelocity = Vector3.zero;
                    ball.Body.angularVelocity = Vector3.zero;
                    var goal = levels.Current.Goal.transform.position;
                    ball.Body.position = goal + Vector3.up * 0.45f;
                    waitUntil = Time.time + 6f;
                    step = 5;
                    return;
                }

                if (step == 5)
                {
                    Check(game.State != GameState.Failed, $"Level {index + 1} failed.");
                    if (game.State != GameState.Completed) return;
                    if (!levels.HasNext)
                    {
                        // Final pass: verify the solo pack exposes three levels
                        // and that a solo board can reach its goal.
                        game.ReturnToMenu();
                        game.SetCoopEnabled(false);
                        Check(!game.CoopEnabled && levels.Count == 3,
                            "Solo flow did not expose three levels.");
                        game.StartAt(0);
                        step = 6;
                        return;
                    }

                    index++;
                    game.NextOrRetry();
                    step = 1;
                }

                if (step == 6 && game.State == GameState.Playing)
                {
                    ball.SetActivePhysics(true);
                    ball.Body.linearVelocity = Vector3.zero;
                    ball.Body.angularVelocity = Vector3.zero;
                    var goal = levels.Current.Goal.transform.position;
                    ball.Body.position = goal + Vector3.up * 0.45f;
                    waitUntil = Time.time + 6f;
                    step = 7;
                    return;
                }

                if (step == 7 && Time.time >= waitUntil)
                {
                    Check(game.State == GameState.Completed,
                        $"Solo level did not complete: {game.State}.");
                    Finish(0, "LEVEL PACK SMOKE PASS: 5 co-op + 3 solo levels, " +
                              "gadgets and goal flow.");
                }
            }
            catch (Exception exception)
            {
                Finish(1, exception.ToString());
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(int code, string message)
        {
            SessionState.EraseBool(Running);
            EditorApplication.update -= Tick;
            if (code == 0) Debug.Log(message);
            else Debug.LogError(message);
            EditorApplication.Exit(code);
        }
    }
}
