using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BearPi.TiltMaze.Editor
{
    internal static class LevelPackInspect
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/TiltMazeCoop.unity");
            var report = new StringBuilder();
            var levels = Object.FindObjectsByType<LevelDefinition>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            report.AppendLine($"levels={levels.Length}");
            var failures = 0;

            foreach (var level in levels)
            {
                var spawn = level.transform.Find("Spawn");
                var gadgets = level.Gadgets;
                int blocks = gadgets != null && gadgets.Blocks != null ? gadgets.Blocks.Length : -1;
                int plates = gadgets != null && gadgets.Plates != null ? gadgets.Plates.Length : -1;
                int doors = gadgets != null && gadgets.Doors != null ? gadgets.Doors.Length : -1;
                report.AppendLine(
                    $"{level.Title}: size={level.BoardSize} tilt={(level.Tilt != null)} " +
                    $"spawn={(spawn != null)} goal={(level.Goal != null)} " +
                    $"mech={(level.Mechanisms != null)} gadgets={(gadgets != null)} " +
                    $"blocks={blocks} plates={plates} doors={doors}");

                if (level.Tilt == null || spawn == null || level.Goal == null ||
                    level.Mechanisms == null || gadgets == null || blocks < 0)
                {
                    failures++;
                }
            }

            var ball = Object.FindAnyObjectByType<BallController>();
            var game = Object.FindAnyObjectByType<GameManager>();
            var manager = Object.FindAnyObjectByType<LevelManager>();
            var camera = Object.FindAnyObjectByType<CameraManager>();
            report.AppendLine($"ball={(ball != null)} game={(game != null)} manager={(manager != null)} camera={(camera != null)}");
            if (ball == null || game == null || manager == null || camera == null) failures++;

            if (game != null)
            {
                var serialized = new SerializedObject(game);
                report.AppendLine($"coop={serialized.FindProperty("coopEnabled").boolValue} " +
                                  $"duel={serialized.FindProperty("duelEnabled").boolValue} " +
                                  $"input={serialized.FindProperty("inputSource").objectReferenceValue}");
            }

            Debug.Log("[LevelPackInspect]\n" + report);
            if (failures > 0)
            {
                Debug.LogError($"[LevelPackInspect] FAILED with {failures} structural problems.");
                EditorApplication.Exit(1);
            }
            else
            {
                Debug.Log("[LevelPackInspect] PASS");
                EditorApplication.Exit(0);
            }
        }
    }
}

