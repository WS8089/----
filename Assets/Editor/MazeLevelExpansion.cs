using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BearPi.TiltMaze.Editor
{
    /// <summary>
    /// Adds two extra maze levels (Frozen Path and Trap Factory) to the
    /// currently open TiltMaze.unity scene, then registers them on the
    /// existing LevelManager. The prototype Switchback level is untouched.
    ///
    /// Usage: open Assets/Scenes/TiltMaze.unity, then run
    /// "Tilt Maze > Add Two Levels". The script is idempotent: it refuses to
    /// run again once the LevelManager already holds three levels.
    /// </summary>
    public static class MazeLevelExpansion
    {
        private const float Cell = 1.75f;
        private const string MaterialsPath = "Assets/Art/Materials";

        // 13 columns x 11 rows. 'I' = ice, '.' = normal ground, ' ' = gap.
        // Every gap has open ice on the rows above and below, so it can be bypassed.
        private static readonly string[] FrozenPathMap =
        {
            "#############",
            "#SIIIIIIIIII#",
            "#IIIIIIIIIII#",
            "#IIIIIII III#",
            "#IIIIIIIIIII#",
            "#IIIII IIIII#",
            "#IIIIIIIIIII#",
            "#IIIIIII III#",
            "#IIIIIIIIIII#",
            "#IIIIIIIIIIG#",
            "#############"
        };

        // 13 columns x 11 rows. 'D' = lift gate, 'T' = sweeper, 'P' = wet.
        // Lift gates span the X axis, so each 'D' must sit in a vertical
        // (row/column) corridor to actually block the Z-axis path. Sweepers
        // span Z, so each 'T' sits in a horizontal corridor.
        private static readonly string[] TrapFactoryMap =
        {
            "#############",
            "#S...P.T...P#",
            "###########.#",
            "###########D#",
            "###########.#",
            "#P..T....P..#",
            "#.#########.#",
            "#D#########.#",
            "#..P.......G#",
            "#############",
            "#############"
        };

        [InitializeOnLoadMethod]
        private static void AutoInstallOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                EditorSceneManager.sceneOpened -= OnSceneOpened;
                EditorSceneManager.sceneOpened += OnSceneOpened;
                InstallLevelsIfNeeded();
            };
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode) => InstallLevelsIfNeeded();

        private static void InstallLevelsIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var levels = Object.FindAnyObjectByType<LevelManager>();
            if (levels != null) AddTwoLevels();
        }

        [MenuItem("Tilt Maze/Add Two Levels")]
        public static void AddTwoLevels()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TiltMaze] Stop Play mode before adding levels.");
                return;
            }

            var levels = Object.FindAnyObjectByType<LevelManager>();
            if (levels == null)
            {
                Debug.LogError("[TiltMaze] No LevelManager found. Open TiltMaze.unity first.");
                return;
            }

            var serialized = new SerializedObject(levels);
            var list = serialized.FindProperty("levels");

            var ball = levels.Ball;
            if (ball == null)
            {
                Debug.LogError("[TiltMaze] LevelManager has no Ball reference.");
                return;
            }

            // Skip only when the scene already holds exactly two level objects
            // and both slots are wired. Otherwise rebuild from scratch so
            // duplicates (e.g. extra L3s) can never linger.
            bool clean = list.arraySize == 3 &&
                list.GetArrayElementAtIndex(1).objectReferenceValue != null &&
                list.GetArrayElementAtIndex(2).objectReferenceValue != null &&
                CountLevelObjects(levels.gameObject.scene) == 2;
            if (clean)
            {
                Debug.Log("[TiltMaze] Levels already installed.");
                return;
            }

            // Remove any stale L2/L3 objects left over from a previous run so
            // the level list never accumulates duplicates.
            RemoveExistingLevelObjects(levels.gameObject.scene);

            var palette = CreatePalette();
            var frozen = BuildLevel("L2 | Frozen Path", "Frozen Path", FrozenPathMap, ball, palette);
            var trap = BuildLevel("L3 | Trap Factory", "Trap Factory", TrapFactoryMap, ball, palette);
            if (frozen == null || trap == null)
            {
                Debug.LogError("[TiltMaze] Failed to build one of the levels. No changes were saved.");
                return;
            }

            list.arraySize = 3;
            list.GetArrayElementAtIndex(1).objectReferenceValue = frozen;
            list.GetArrayElementAtIndex(2).objectReferenceValue = trap;
            serialized.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(levels.gameObject.scene);
            EditorSceneManager.SaveScene(levels.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[TiltMaze] Added Frozen Path and Trap Factory. Levels are now: " +
                      "0=Switchback, 1=Frozen Path, 2=Trap Factory.");
        }

        [MenuItem("Tilt Maze/Rebuild Two Levels")]
        public static void RebuildTwoLevels()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[TiltMaze] Stop Play mode before rebuilding levels.");
                return;
            }

            var levels = Object.FindAnyObjectByType<LevelManager>();
            if (levels == null)
            {
                Debug.LogError("[TiltMaze] No LevelManager found. Open TiltMaze.unity first.");
                return;
            }

            RemoveExistingLevelObjects(levels.gameObject.scene);
            AddTwoLevels();
        }

        private static int CountLevelObjects(Scene scene)
        {
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("L2 | ") || root.name.StartsWith("L3 | "))
                {
                    count++;
                }
            }
            return count;
        }

        private static void RemoveExistingLevelObjects(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("L2 | ") || root.name.StartsWith("L3 | "))
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        private static LevelDefinition BuildLevel(string objectName, string title, string[] map,
            BallController ball, Palette palette)
        {
            var board = new GameObject(objectName);
            var body = board.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var tilt = board.AddComponent<MazeTiltController>();
            var deck = Child(board.transform, "Deck");
            var walls = Child(board.transform, "Walls");
            var details = Child(board.transform, "Markers");

            var span = new Vector3(map[0].Length * Cell, 0.34f, map.Length * Cell);
            Primitive("Chassis", PrimitiveType.Cube, deck, new Vector3(0f, -0.41f, 0f), span, palette.chassis);
            Primitive("Lower rim", PrimitiveType.Cube, deck, new Vector3(0f, -0.61f, 0f),
                new Vector3(span.x - 0.14f, 0.09f, span.z - 0.14f), palette.cap);

            Transform spawn = null;
            GoalTrigger goal = null;
            var actuators = new List<MechanismActuator>();

            for (int row = 0; row < map.Length; row++)
            for (int column = 0; column < map[row].Length; column++)
            {
                char tile = map[row][column];
                var point = CellPosition(map, column, row);

                if (tile == ' ')
                {
                    Primitive("Drop warning", PrimitiveType.Cube, details,
                        point + new Vector3(-Cell * 0.54f, 0.012f, 0f),
                        new Vector3(0.075f, 0.024f, Cell - 0.13f), palette.gold);
                    continue;
                }

                if (tile == '#')
                {
                    var block = Primitive($"Wall {column:00}-{row:00}", PrimitiveType.Cube, walls,
                        point + Vector3.up * 0.44f, new Vector3(Cell, 0.88f, Cell), palette.wall, true);
                    block.GetComponent<Collider>().sharedMaterial = palette.grip;
                    Primitive("Cap", PrimitiveType.Cube, block.transform.parent,
                        point + Vector3.up * 0.88f, new Vector3(Cell - 0.055f, 0.07f, Cell - 0.055f), palette.cap);
                    continue;
                }

                var kind = tile switch
                {
                    'I' => TerrainKind.Ice,
                    'W' => TerrainKind.Water,
                    'P' => TerrainKind.Wet,
                    _ => TerrainKind.Normal
                };
                var surface = kind switch
                {
                    TerrainKind.Ice => palette.ice,
                    TerrainKind.Water => palette.water,
                    TerrainKind.Wet => palette.wet,
                    _ => (row + column) % 2 == 0 ? palette.floor : palette.floorAlt
                };
                var plate = Primitive($"Tile {column:00}-{row:00}", PrimitiveType.Cube, deck,
                    point + Vector3.down * 0.12f, new Vector3(Cell, 0.24f, Cell), surface, true);
                plate.GetComponent<Collider>().sharedMaterial = kind switch
                {
                    TerrainKind.Ice => palette.iceContact,
                    TerrainKind.Wet => palette.wetContact,
                    _ => palette.grip
                };
                var zone = plate.AddComponent<TerrainZone>();
                Assign(zone, "kind", kind,
                    "drag", kind == TerrainKind.Water ? 2.8f : 0f,
                    "lateralSlip", kind == TerrainKind.Wet ? 0.75f : 0f);

                if (tile == 'D')
                {
                    var gate = Actuator($"{objectName} | Lift gate {actuators.Count + 1}",
                        MechanismKind.LiftGate, point + Vector3.up * 0.42f, Vector3.up * 1.48f,
                        new Vector3(1.69f, 0.84f, 0.25f), palette.gold, 6.3f, 0f);
                    actuators.Add(gate);
                    Primitive("Gate jamb", PrimitiveType.Cube, details,
                        point + new Vector3(-0.89f, 0.63f, 0f), new Vector3(0.13f, 1.28f, 0.44f), palette.gold);
                    Primitive("Gate jamb", PrimitiveType.Cube, details,
                        point + new Vector3(0.89f, 0.63f, 0f), new Vector3(0.13f, 1.28f, 0.44f), palette.gold);
                }

                if (tile == 'T')
                {
                    var sweeper = Actuator($"{objectName} | Sweeper {actuators.Count + 1}",
                        MechanismKind.Sweeper, point + Vector3.up * 0.24f, Vector3.zero,
                        new Vector3(0.34f, 0.48f, 0.40f), palette.coral, 3.4f, 15f);
                    actuators.Add(sweeper);
                    Primitive("Sweep track", PrimitiveType.Cube, details, point + Vector3.up * 0.012f,
                        new Vector3(0.49f, 0.023f, 1.67f), palette.chassis);
                }

                if (tile == 'S')
                {
                    spawn = Child(board.transform, "Spawn");
                    spawn.localPosition = point + Vector3.up * 0.36f;
                    Primitive("Start marker", PrimitiveType.Cylinder, details, point + Vector3.up * 0.007f,
                        new Vector3(0.86f, 0.007f, 0.86f), palette.gold);
                }

                if (tile == 'G')
                {
                    var target = Child(details, "Goal");
                    target.localPosition = point;
                    var collider = target.gameObject.AddComponent<BoxCollider>();
                    collider.center = Vector3.up * 0.35f;
                    collider.size = new Vector3(1.04f, 0.7f, 1.04f);
                    collider.isTrigger = true;
                    goal = target.gameObject.AddComponent<GoalTrigger>();
                    var goalRing = Primitive("Goal marker", PrimitiveType.Cylinder, target,
                        Vector3.up * 0.012f, new Vector3(1.14f, 0.012f, 1.14f), palette.mint);
                    Primitive("Goal inset", PrimitiveType.Cylinder, target, Vector3.up * 0.019f,
                        new Vector3(0.78f, 0.013f, 0.78f), palette.chassis);
                    Primitive("Goal center", PrimitiveType.Cylinder, target, Vector3.up * 0.023f,
                        new Vector3(0.33f, 0.014f, 0.33f), palette.mint);
                    Assign(target.gameObject.AddComponent<GoalBeacon>(), "ring", goalRing.transform);
                }
            }

            if (spawn == null || goal == null)
            {
                Debug.LogError($"[TiltMaze] {objectName}: missing spawn or goal. Level discarded.");
                Object.DestroyImmediate(board);
                return null;
            }

            var level = board.AddComponent<LevelDefinition>();
            var mechanisms = board.AddComponent<MechanismManager>();
            Assign(mechanisms, "tilt", tilt, "ball", ball);
            AssignList(mechanisms, "actuators", actuators.ToArray());
            Assign(level,
                "title", title,
                "tilt", tilt,
                "spawn", spawn,
                "goal", goal,
                "mechanisms", mechanisms,
                "boardSize", new Vector2(map[0].Length * Cell, map.Length * Cell));

            // Keep only the prototype visible in the editor. The LevelManager
            // activates the right board at runtime. Actuators are deactivated
            // explicitly so we do not rely on OnDisable firing in edit mode.
            foreach (var actuator in actuators) actuator.gameObject.SetActive(false);
            board.SetActive(false);

            Debug.Log($"[TiltMaze] Built level: {objectName} ({map[0].Length}x{map.Length})");
            return level;
        }

        private static Palette CreatePalette()
        {
            var mint = Surface("Mint", "#64F4BB", 0.22f, 0.66f);
            mint.EnableKeyword("_EMISSION");
            mint.SetColor("_EmissionColor", ColorOf("#45D89B") * 0.32f);

            return new Palette
            {
                chassis = Surface("Chassis", "#172832", 0.18f, 0.48f),
                floor = Surface("Slate", "#536F7A", 0.05f, 0.36f),
                floorAlt = Surface("Slate Light", "#577582", 0.05f, 0.36f),
                wall = Surface("Wall", "#293F4C", 0.1f, 0.33f),
                cap = Surface("Wall Cap", "#435D6D", 0.14f, 0.5f),
                gold = Surface("Amber", "#FFAF51", 0.22f, 0.64f),
                mint = mint,
                ice = Surface("Ice", "#78D8EC", 0.18f, 0.84f),
                water = Surface("Water", "#277DCA", 0.12f, 0.79f),
                wet = Surface("Wet", "#906CBC", 0.1f, 0.8f),
                coral = Surface("Hazard", "#FA6F53", 0.12f, 0.54f),
                iceContact = Contact("Ice Contact", 0.025f, 0.03f),
                wetContact = Contact("Wet Contact", 0.17f, 0.06f),
                grip = Contact("Board Contact", 0.54f, 0.04f)
            };
        }

        private sealed class Palette
        {
            public Material chassis, floor, floorAlt, wall, cap, gold, mint, ice, water, wet, coral;
            public PhysicsMaterial iceContact, wetContact, grip;
        }

        private static MechanismActuator Actuator(string name, MechanismKind kind, Vector3 anchor,
            Vector3 startOffset, Vector3 scale, Material material, float period, float damage)
        {
            var item = new GameObject(name);
            item.transform.position = anchor + startOffset;
            Primitive("Body", PrimitiveType.Cube, item.transform, Vector3.zero, scale, material, true);
            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var actuator = item.AddComponent<MechanismActuator>();
            Assign(actuator, "kind", kind, "boardAnchor", anchor, "period", period, "trapDamage", damage);
            return actuator;
        }

        private static Vector3 CellPosition(string[] map, int column, int row) =>
            new((column - (map[0].Length - 1) * 0.5f) * Cell, 0f,
                ((map.Length - 1) * 0.5f - row) * Cell);

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static GameObject Primitive(string name, PrimitiveType shape, Transform parent,
            Vector3 position, Vector3 size, Material material, bool collision = false)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }

        private static Color ColorOf(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var color);
            return color;
        }

        private static Material Surface(string name, string hex, float metallic, float gloss)
        {
            var path = $"{MaterialsPath}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = ColorOf(hex);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", gloss);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static PhysicsMaterial Contact(string name, float friction, float bounce)
        {
            var path = $"{MaterialsPath}/{name}.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null)
            {
                material = new PhysicsMaterial(name);
                AssetDatabase.CreateAsset(material, path);
            }

            material.dynamicFriction = friction;
            material.staticFriction = friction;
            material.bounciness = bounce;
            material.frictionCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void AssignList(Component component, string field, params Object[] values)
        {
            var serialized = new SerializedObject(component);
            var list = serialized.FindProperty(field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Assign(Component component, params object[] fields)
        {
            var serialized = new SerializedObject(component);
            for (int i = 0; i < fields.Length; i += 2)
            {
                var property = serialized.FindProperty((string)fields[i]);
                switch (fields[i + 1])
                {
                    case float number: property.floatValue = number; break;
                    case Vector2 vector: property.vector2Value = vector; break;
                    case Vector3 vector: property.vector3Value = vector; break;
                    case string text: property.stringValue = text; break;
                    case System.Enum choice: property.enumValueIndex = System.Convert.ToInt32(choice); break;
                    default: property.objectReferenceValue = (Object)fields[i + 1]; break;
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}