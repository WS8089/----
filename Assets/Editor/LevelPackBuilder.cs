using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace BearPi.TiltMaze.Editor
{
    /// <summary>
    /// Builds a separate co-op scene with the five level-pack maps, three new
    /// gadgets and the existing ball/camera/UI systems. Kept separate from
    /// TiltMazeSceneBuilder so the original scene and smoke test stay intact.
    /// </summary>
    public static class LevelPackBuilder
    {
        private const string ScenePath = "Assets/Scenes/TiltMazeCoop.unity";
        private const string MaterialsPath = "Assets/Art/Materials";
        private const float Cell = 1.75f;

        private sealed class Mats
        {
            public Material baseMat;
            public Material floor;
            public Material floorAlt;
            public Material wall;
            public Material cap;
            public Material gold;
            public Material mint;
            public Material voidMat;
            public Material ice;
            public Material water;
            public Material wet;
            public Material coral;
            public PhysicsMaterial iceContact;
            public PhysicsMaterial wetContact;
            public PhysicsMaterial grip;
            public PhysicsMaterial ballContact;
        }

        [MenuItem("Tilt Maze/Open Co-op Scene")]
        public static void OpenScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tilt Maze/Build Co-op Level Pack")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mats = LoadMaterials();

            var coopSpecs = LevelCatalog.Levels;
            var soloSpecs = SoloLevelCatalog.Levels;
            var boards = new LevelDefinition[coopSpecs.Length + soloSpecs.Length];
            var rigs = new GadgetRig[boards.Length];
            var actuators = new MechanismActuator[boards.Length][];
            for (int i = 0; i < coopSpecs.Length; i++)
                boards[i] = BuildBoard(coopSpecs[i], mats, i, true, out rigs[i], out actuators[i]);
            for (int i = 0; i < soloSpecs.Length; i++)
            {
                int index = coopSpecs.Length + i;
                boards[index] = BuildBoard(soloSpecs[i], mats, index, false,
                    out rigs[index], out actuators[index]);
            }

            // Keep the scene view readable and stop inactive levels from
            // contributing colliders: only the first board is visible in the
            // saved scene. LevelManager turns the others on when selected.
            for (int i = 1; i < boards.Length; i++)
            {
                boards[i].gameObject.SetActive(false);
                rigs[i].SetGadgetsActive(false);
                if (actuators[i] == null) continue;
                foreach (var actuator in actuators[i])
                    if (actuator != null) actuator.gameObject.SetActive(false);
            }

            var spawnPoint = boards[0].transform.Find("Spawn");
            var ball = BuildBall(spawnPoint != null ? spawnPoint.position : Vector3.up * 0.36f, mats);
            var ballDrive = ball.gameObject.AddComponent<BallDriveController>();

            foreach (var board in boards)
                Assign(board.Mechanisms, "ball", ball);
            foreach (var rig in rigs)
                rig.BindBall(ball);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var view = cameraObject.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = ColorOf("#0D1724");
            view.orthographic = true;
            view.orthographicSize = 10.2f;
            cameraObject.transform.position = new Vector3(0f, 20f, -11f);
            cameraObject.transform.LookAt(Vector3.zero);
            cameraObject.AddComponent<AudioListener>();
            var cameras = cameraObject.AddComponent<CameraManager>();

            BuildStudio(mats);

            var session = new GameObject("Session");
            var keyboard = session.AddComponent<KeyboardInputSource>();
            session.AddComponent<MockInputSource>();
            var udp = session.AddComponent<UdpInputSource>();
            var levels = session.AddComponent<LevelManager>();
            Assign(levels, "ball", ball);
            AssignList(levels, "levels", boards);
            Assign(levels, "coopMode", true);
            Assign(cameras, "levels", levels);

            var feedback = session.AddComponent<GameFeedback>();
            var audio = session.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var local = session.AddComponent<LocalFeedbackSink>();
            AssignList(feedback, "sinks", local);

            var terrain = ball.gameObject.AddComponent<TerrainController>();
            Assign(terrain, "levels", levels);
            var skills = ball.gameObject.AddComponent<SkillManager>();
            var shield = CreateShield(ball.transform, mats);
            Assign(skills, "levels", levels, "feedback", feedback, "shieldVisual", shield);
            var damage = ball.gameObject.AddComponent<BallDamageSystem>();
            Assign(damage, "feedback", feedback);

            var game = session.AddComponent<GameManager>();
            Assign(game,
                "inputSource", keyboard,
                "levels", levels,
                "cameras", cameras,
                "skills", skills,
                "damage", damage,
                "terrain", terrain,
                "feedback", feedback,
                "keyboardInput", keyboard,
                "udpInput", udp,
                "ballDrive", ballDrive,
                "duelEnabled", false,
                "coopEnabled", true,
                "preferMotionCoop", true);

            BuildInterface(game, levels, cameras, keyboard, damage, skills, terrain);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Co-op level pack saved to {ScenePath} with {boards.Length} levels.");
        }

        private static LevelDefinition BuildBoard(LevelSpec spec, Mats mats, int index, bool coop,
            out GadgetRig rig, out MechanismActuator[] levelActuators)
        {
            var board = new GameObject($"Level {index + 1:00} | {spec.title}");
            var body = board.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var tilt = board.AddComponent<MazeTiltController>();

            var deck = Child(board.transform, "Deck");
            var walls = Child(board.transform, "Walls");
            var details = Child(board.transform, "Markers");

            int width = spec.Width;
            int height = spec.Height;
            var span = new Vector3(width * Cell, 0.34f, height * Cell);
            Primitive("Chassis", PrimitiveType.Cube, deck, new Vector3(0f, -0.41f, 0f), span, mats.baseMat);
            Primitive("Lower rim", PrimitiveType.Cube, deck, new Vector3(0f, -0.61f, 0f),
                new Vector3(span.x - 0.14f, 0.09f, span.z - 0.14f), mats.cap);

            Transform spawn = null;
            GoalTrigger goal = null;
            var actuators = new List<MechanismActuator>();

            for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
            {
                char tile = spec.map[row][column];
                var point = CellPosition(column, row, width, height);
                if (tile == ' ')
                {
                    Primitive("Drop warning", PrimitiveType.Cube, details,
                        point + new Vector3(-Cell * 0.54f, 0.012f, 0f),
                        new Vector3(0.075f, 0.024f, Cell - 0.13f), mats.gold);
                    continue;
                }

                if (tile == '#')
                {
                    var block = Primitive($"Wall {column:00}-{row:00}", PrimitiveType.Cube, walls,
                        point + Vector3.up * 0.44f, new Vector3(Cell, 0.88f, Cell), mats.wall, true);
                    block.GetComponent<Collider>().sharedMaterial = mats.grip;
                    Primitive("Cap", PrimitiveType.Cube, block.transform.parent,
                        point + Vector3.up * 0.88f,
                        new Vector3(Cell - 0.055f, 0.07f, Cell - 0.055f), mats.cap);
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
                    TerrainKind.Ice => mats.ice,
                    TerrainKind.Water => mats.water,
                    TerrainKind.Wet => mats.wet,
                    _ => (row + column) % 2 == 0 ? mats.floor : mats.floorAlt
                };
                var plate = Primitive($"Tile {column:00}-{row:00}", PrimitiveType.Cube, deck,
                    point + Vector3.down * 0.12f, new Vector3(Cell, 0.24f, Cell), surface, true);
                plate.GetComponent<Collider>().sharedMaterial = kind switch
                {
                    TerrainKind.Ice => mats.iceContact,
                    TerrainKind.Wet => mats.wetContact,
                    _ => mats.grip
                };
                var zone = plate.AddComponent<TerrainZone>();
                Assign(zone, "kind", kind,
                    "drag", kind == TerrainKind.Water ? 2.8f : 0f,
                    "lateralSlip", kind == TerrainKind.Wet ? 0.75f : 0f);

                if (tile == 'D' || tile == 'd')
                {
                    bool alongZ = tile == 'd';
                    actuators.Add(Actuator("Timed gate", MechanismKind.LiftGate,
                        point + Vector3.up * 0.42f, Vector3.up * 1.48f,
                        new Vector3(1.69f, 0.84f, 0.25f), mats.gold, 6.3f, 0f, alongZ));
                    if (alongZ)
                    {
                        Primitive("Gate jamb", PrimitiveType.Cube, details,
                            point + new Vector3(0f, 0.63f, -0.89f), new Vector3(0.44f, 1.28f, 0.13f), mats.gold);
                        Primitive("Gate jamb", PrimitiveType.Cube, details,
                            point + new Vector3(0f, 0.63f, 0.89f), new Vector3(0.44f, 1.28f, 0.13f), mats.gold);
                    }
                    else
                    {
                        Primitive("Gate jamb", PrimitiveType.Cube, details,
                            point + new Vector3(-0.89f, 0.63f, 0f), new Vector3(0.13f, 1.28f, 0.44f), mats.gold);
                        Primitive("Gate jamb", PrimitiveType.Cube, details,
                            point + new Vector3(0.89f, 0.63f, 0f), new Vector3(0.13f, 1.28f, 0.44f), mats.gold);
                    }
                }
                if (tile == 'T')
                {
                    actuators.Add(Actuator("Sweeper", MechanismKind.Sweeper,
                        point + Vector3.up * 0.24f, Vector3.zero,
                        new Vector3(0.34f, 0.48f, 0.40f), mats.coral, 3.4f, 15f));
                    Primitive("Sweep track", PrimitiveType.Cube, details, point + Vector3.up * 0.012f,
                        new Vector3(0.49f, 0.023f, 1.67f), mats.baseMat);
                }

                if (tile == 'S')
                {
                    spawn = Child(board.transform, "Spawn");
                    spawn.localPosition = point + Vector3.up * 0.36f;
                    Primitive("Start marker", PrimitiveType.Cylinder, details,
                        point + Vector3.up * 0.007f, new Vector3(0.86f, 0.007f, 0.86f), mats.gold);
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
                        Vector3.up * 0.012f, new Vector3(1.14f, 0.012f, 1.14f), mats.mint);
                    Primitive("Goal inset", PrimitiveType.Cylinder, target, Vector3.up * 0.019f,
                        new Vector3(0.78f, 0.013f, 0.78f), mats.baseMat);
                    Primitive("Goal center", PrimitiveType.Cylinder, target, Vector3.up * 0.023f,
                        new Vector3(0.33f, 0.014f, 0.33f), mats.mint);
                    Assign(target.gameObject.AddComponent<GoalBeacon>(), "ring", goalRing.transform);
                }
            }

            var blocks = new List<TiltBlock>();
            var doors = new List<PanelDoor>();
            var plates = new List<PressurePlate>();

            foreach (var gadget in spec.gadgets)
            {
                if (gadget.type == GadgetType.Door)
                    doors.Add(BuildDoor(details, gadget, mats, width, height));
            }

            var crates = new List<TiltBlock>();
            var crateSpecs = new List<GadgetSpec>();
            foreach (var gadget in spec.gadgets)
            {
                if (gadget.type == GadgetType.Wall)
                {
                    blocks.Add(BuildWallBlock(gadget, mats, width, height));
                }
                else if (gadget.type == GadgetType.Crate)
                {
                    var crate = BuildCrateBlock(gadget, mats, width, height);
                    blocks.Add(crate);
                    crates.Add(crate);
                    crateSpecs.Add(gadget);
                }
            }

            for (int i = 0; i < crates.Count; i++)
            {
                var door = doors.Count > 0
                    ? doors[Mathf.Clamp(crateSpecs[i].link, 0, doors.Count - 1)]
                    : null;
                plates.Add(BuildPlate(crateSpecs[i], crates[i], door, mats, width, height));
            }

            var mechanisms = board.AddComponent<MechanismManager>();
            Assign(mechanisms, "tilt", tilt);
            levelActuators = actuators.ToArray();
            AssignList(mechanisms, "actuators", levelActuators);

            rig = board.AddComponent<GadgetRig>();
            rig.Configure(tilt, blocks.ToArray(), plates.ToArray(), doors.ToArray());

            var level = board.AddComponent<LevelDefinition>();
            Assign(level,
                "title", spec.title,
                "coop", coop,
                "tilt", tilt,
                "spawn", spawn,
                "goal", goal,
                "mechanisms", mechanisms,
                "gadgets", rig,
                "boardSize", new Vector2(width * Cell, height * Cell));
            return level;
        }

        private static TiltBlock BuildWallBlock(GadgetSpec spec, Mats mats, int width, int height)
        {
            var home = CellPosition(spec.cell.x, spec.cell.y, width, height);
            var pocket = CellPosition(spec.target.x, spec.target.y, width, height);
            var axis = pocket - home;
            var item = new GameObject($"Moving wall {spec.cell.x}-{spec.cell.y}");
            item.transform.position = home + Vector3.up * 0.44f;

            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var collider = item.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.66f, 0.88f, 1.66f);

            var block = item.AddComponent<TiltBlock>();
            block.Configure(TiltBlockKind.Wall, home + Vector3.up * 0.44f, axis, axis.magnitude,
                spec.spring ? 1.5f : 0f, spec.spring ? 1.0f : 1.2f, 3.2f);

            Primitive("Body", PrimitiveType.Cube, item.transform, Vector3.zero,
                new Vector3(1.66f, 0.88f, 1.66f), mats.wall);
            Primitive("Cap", PrimitiveType.Cube, item.transform, new Vector3(0f, 0.475f, 0f),
                new Vector3(1.60f, 0.07f, 1.60f), mats.cap);
            Primitive("Amber band", PrimitiveType.Cube, item.transform, new Vector3(0f, 0.02f, 0f),
                new Vector3(1.68f, 0.12f, 1.68f), mats.gold);
            return block;
        }

        private static TiltBlock BuildCrateBlock(GadgetSpec spec, Mats mats, int width, int height)
        {
            var home = CellPosition(spec.cell.x, spec.cell.y, width, height);
            var plate = CellPosition(spec.target.x, spec.target.y, width, height);
            var axis = plate - home;
            var item = new GameObject($"Crate {spec.cell.x}-{spec.cell.y}");
            item.transform.position = home + Vector3.up * 0.43f;

            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var collider = item.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.86f, 0.86f, 0.86f);

            var block = item.AddComponent<TiltBlock>();
            block.Configure(TiltBlockKind.Crate, home + Vector3.up * 0.43f, axis, axis.magnitude,
                1.5f, 1.0f, 2.6f);

            Primitive("Body", PrimitiveType.Cube, item.transform, Vector3.zero,
                new Vector3(0.86f, 0.86f, 0.86f), mats.baseMat);
            Primitive("Amber top", PrimitiveType.Cube, item.transform, new Vector3(0f, 0.33f, 0f),
                new Vector3(0.80f, 0.08f, 0.80f), mats.gold);
            Primitive("Mint foot", PrimitiveType.Cube, item.transform, new Vector3(0f, -0.33f, 0f),
                new Vector3(0.90f, 0.08f, 0.90f), mats.mint);
            return block;
        }

        private static PanelDoor BuildDoor(Transform details, GadgetSpec spec, Mats mats,
            int width, int height)
        {
            var anchor = CellPosition(spec.cell.x, spec.cell.y, width, height);
            var item = new GameObject($"Panel door {spec.cell.x}-{spec.cell.y}");
            item.transform.position = anchor + Vector3.up * 0.42f;
            item.transform.rotation = spec.alongZ
                ? Quaternion.Euler(0f, 90f, 0f)
                : Quaternion.identity;

            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var collider = item.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.69f, 0.84f, 0.25f);

            var door = item.AddComponent<PanelDoor>();
            door.Configure(anchor, 0.42f, 1.48f, 3.0f, 0.25f, spec.alongZ);

            Primitive("Panel", PrimitiveType.Cube, item.transform, Vector3.zero,
                new Vector3(1.69f, 0.84f, 0.25f), mats.wall);
            Primitive("Amber strip", PrimitiveType.Cube, item.transform, new Vector3(0f, 0.36f, 0.02f),
                new Vector3(1.69f, 0.09f, 0.28f), mats.gold);
            if (spec.alongZ)
            {
                Primitive("Door jamb", PrimitiveType.Cube, details,
                    anchor + new Vector3(0f, 0.63f, -0.89f), new Vector3(0.44f, 1.28f, 0.13f), mats.gold);
                Primitive("Door jamb", PrimitiveType.Cube, details,
                    anchor + new Vector3(0f, 0.63f, 0.89f), new Vector3(0.44f, 1.28f, 0.13f), mats.gold);
            }
            else
            {
                Primitive("Door jamb", PrimitiveType.Cube, details,
                    anchor + new Vector3(-0.89f, 0.63f, 0f), new Vector3(0.13f, 1.28f, 0.44f), mats.gold);
                Primitive("Door jamb", PrimitiveType.Cube, details,
                    anchor + new Vector3(0.89f, 0.63f, 0f), new Vector3(0.13f, 1.28f, 0.44f), mats.gold);
            }
            return door;
        }

        private static PressurePlate BuildPlate(GadgetSpec crateSpec, TiltBlock crate,
            PanelDoor door, Mats mats, int width, int height)
        {
            var anchor = CellPosition(crateSpec.target.x, crateSpec.target.y, width, height);
            var item = new GameObject($"Pressure plate {crateSpec.target.x}-{crateSpec.target.y}");
            item.transform.position = anchor;

            var glow = new GameObject("Glow");
            glow.transform.SetParent(item.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.022f, 0f);
            glow.SetActive(false);

            Primitive("Pad", PrimitiveType.Cylinder, item.transform, new Vector3(0f, 0.01f, 0f),
                new Vector3(1.02f, 0.02f, 1.02f), mats.floorAlt);
            Primitive("Rim", PrimitiveType.Cylinder, item.transform, new Vector3(0f, 0.012f, 0f),
                new Vector3(1.10f, 0.012f, 1.10f), mats.mint);
            Primitive("Glow disc", PrimitiveType.Cylinder, glow.transform, Vector3.zero,
                new Vector3(0.88f, 0.006f, 0.88f), mats.mint);

            var plate = item.AddComponent<PressurePlate>();
            plate.Configure(anchor, 0.42f, crate, door, glow);
            return plate;
        }

        private static BallController BuildBall(Vector3 spawn, Mats mats)
        {
            var item = new GameObject("Ball");
            item.transform.position = spawn;

            var shell = Primitive("Sphere shell", PrimitiveType.Sphere, item.transform, Vector3.zero,
                Vector3.one * 0.56f, mats.gold);
            Primitive("Dark face", PrimitiveType.Sphere, shell.transform, Vector3.up * 0.465f,
                new Vector3(0.34f, 0.09f, 0.34f), mats.baseMat);
            Primitive("Dark side", PrimitiveType.Sphere, shell.transform, Vector3.forward * 0.465f,
                new Vector3(0.34f, 0.34f, 0.09f), mats.baseMat);

            var sphere = item.AddComponent<SphereCollider>();
            sphere.radius = 0.28f;
            sphere.sharedMaterial = mats.ballContact;

            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearDamping = 0.32f;
            body.angularDamping = 0.12f;
            body.maxAngularVelocity = 36f;
            body.solverIterations = 12;
            body.solverVelocityIterations = 5;

            return item.AddComponent<BallController>();
        }

        private static void BuildStudio(Mats mats)
        {
            var studio = new GameObject("Studio");
            var key = Child(studio.transform, "Key light").gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.02f;
            key.color = ColorOf("#FFF1DE");
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(51f, -32f, 0f);

            var fill = Child(studio.transform, "Fill light").gameObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.30f;
            fill.color = ColorOf("#9AD8FF");
            fill.transform.rotation = Quaternion.Euler(32f, 148f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ColorOf("#7B909D");
            Primitive("Backdrop", PrimitiveType.Cube, studio.transform, Vector3.down * 5.8f,
                new Vector3(170f, 0.1f, 170f), mats.voidMat);
        }

        private static void BuildInterface(GameManager game, LevelManager levels,
            CameraManager cameras, KeyboardInputSource keyboard, BallDamageSystem damage,
            SkillManager skills, TerrainController terrain)
        {
            var item = new GameObject("Interface");
            var document = item.AddComponent<UIDocument>();
            document.panelSettings = CreatePanel();
            document.visualTreeAsset =
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/TiltMaze.uxml");
            var hud = item.AddComponent<MazeHud>();
            Assign(hud,
                "game", game,
                "levels", levels,
                "cameras", cameras,
                "bindings", keyboard,
                "damage", damage,
                "skills", skills,
                "terrain", terrain);
        }

        private static Mats LoadMaterials()
        {
            return new Mats
            {
                baseMat = Surface("Chassis", "#172832", 0.18f, 0.48f),
                floor = Surface("Slate", "#536F7A", 0.05f, 0.36f),
                floorAlt = Surface("Slate Light", "#577582", 0.05f, 0.36f),
                wall = Surface("Wall", "#293F4C", 0.1f, 0.33f),
                cap = Surface("Wall Cap", "#435D6D", 0.14f, 0.5f),
                gold = Surface("Amber", "#FFAF51", 0.22f, 0.64f),
                mint = Surface("Mint", "#64F4BB", 0.22f, 0.66f),
                voidMat = Surface("Backdrop", "#091625", 0f, 0.2f),
                ice = Surface("Ice", "#78D8EC", 0.18f, 0.84f),
                water = Surface("Water", "#277DCA", 0.12f, 0.79f),
                wet = Surface("Wet", "#906CBC", 0.1f, 0.8f),
                coral = Surface("Hazard", "#FA6F53", 0.12f, 0.54f),
                iceContact = Contact("Ice Contact", 0.025f, 0.03f),
                wetContact = Contact("Wet Contact", 0.17f, 0.06f),
                grip = Contact("Board Contact", 0.54f, 0.04f),
                ballContact = Contact("Ball Contact", 0.46f, 0.16f)
            };
        }

        private static PanelSettings CreatePanel()
        {
            const string path = "Assets/UI/Panel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, path);
            }

            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/Runtime.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1440, 810);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.45f;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static GameObject CreateShield(Transform ball, Mats mats)
        {
            var shield = Child(ball, "Shield field");
            var material = Surface("Shield Field", "#84F4D8", 0f, 0.6f);
            for (int i = 0; i < 3; i++)
            {
                var ring = Child(shield, "Shield ring");
                ring.localRotation = Quaternion.Euler(i * 60f, i * 42f, 0f);
                var line = ring.gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = false;
                line.loop = true;
                line.positionCount = 48;
                line.widthMultiplier = 0.022f;
                for (int j = 0; j < line.positionCount; j++)
                {
                    float angle = j * Mathf.PI * 2f / line.positionCount;
                    line.SetPosition(j, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.37f);
                }
            }
            shield.gameObject.SetActive(false);
            return shield.gameObject;
        }

        private static MechanismActuator Actuator(string name, MechanismKind kind, Vector3 anchor,
            Vector3 startOffset, Vector3 scale, Material material, float period, float damage,
            bool alongZ = false)
        {
            var item = new GameObject(name);
            item.transform.position = anchor + startOffset;
            var localRotation = alongZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            item.transform.rotation = localRotation;
            Primitive("Body", PrimitiveType.Cube, item.transform, Vector3.zero, scale, material, true);
            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var actuator = item.AddComponent<MechanismActuator>();
            Assign(actuator, "kind", kind, "boardAnchor", anchor, "period", period,
                "trapDamage", damage, "localRotation", localRotation);
            return actuator;
        }

        private static Vector3 CellPosition(int column, int row, int width, int height) =>
            new((column - (width - 1) * 0.5f) * Cell, 0f,
                ((height - 1) * 0.5f - row) * Cell);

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
                if (property == null)
                {
                    Debug.LogError($"[LevelPack] Missing field {fields[i]} on {component.GetType().Name}");
                    continue;
                }

                switch (fields[i + 1])
                {
                    case float number: property.floatValue = number; break;
                    case bool flag: property.boolValue = flag; break;
                    case string text: property.stringValue = text; break;
                    case Vector3 v3: property.vector3Value = v3; break;
                    case Vector2 v2: property.vector2Value = v2; break;
                    case Quaternion q: property.quaternionValue = q; break;
                    case System.Enum choice: property.enumValueIndex = System.Convert.ToInt32(choice); break;
                    default: property.objectReferenceValue = (Object)fields[i + 1]; break;
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

