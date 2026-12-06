using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace DualLiftRescue
{
    public static class PrototypeSceneBuilder
    {
        public const string Folder = "Assets/Dual Lift Rescue";
        public const string ScenePath = Folder + "/Rescue Mission.unity";
        private const float CabinX = 0.61f;

        private static readonly Color Ink = Hex(0x192D3D);
        private static readonly Color Rail = Hex(0x506675);
        private static readonly Color Concrete = Hex(0xDBCFBA);
        private static readonly Color Plaster = Hex(0xF0DCC3);
        private static readonly Color Sage = Hex(0xA6B6AA);
        private static readonly Color Sand = Hex(0xD8A97E);
        private static readonly Color Blue = Hex(0x2588E8);
        private static readonly Color Orange = Hex(0xF6983F);
        private static readonly Color Mint = Hex(0x77DDAC);
        private static readonly Color Glass = Hex(0x729BAA);

        private static readonly Dictionary<Color, Material> Materials = new();

        [MenuItem("Tools/Dual Lift Rescue/Generate Campaign")]
        [MenuItem("Tools/Dual Lift Rescue/Generate Test Level")]
        public static void Generate()
        {
            Scene existing = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || (existing.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()))
                return;

            Materials.Clear();
            if (!AssetDatabase.IsValidFolder(Folder + "/Materials"))
                AssetDatabase.CreateFolder(Folder, "Materials");
            string missionsFolder = Folder + "/Missions";
            if (!AssetDatabase.IsValidFolder(missionsFolder))
                AssetDatabase.CreateFolder(Folder, "Missions");

            var campaignScenes = new List<EditorBuildSettingsScene>();
            for (int index = 0; index < MissionCatalog.Count; index++)
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                PopulateMission(index);
                string path = index == 0 ? ScenePath : $"{missionsFolder}/{MissionCatalog.SceneName(index)}.unity";
                if (!EditorSceneManager.SaveScene(scene, path))
                    throw new System.InvalidOperationException($"Could not save {path}");
                campaignScenes.Add(new EditorBuildSettingsScene(path, true));
            }

            foreach (EditorBuildSettingsScene existingScene in EditorBuildSettings.scenes)
                if (!campaignScenes.Exists(entry => entry.path == existingScene.path))
                    campaignScenes.Add(existingScene);
            EditorBuildSettings.scenes = campaignScenes.ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private static void PopulateMission(int index)
        {
            Mission mission = MissionCatalog.Get(index);
            int top = mission.Floors - 1;
            float extension = Height(top - 5);
            float center = 4.13f + extension * 0.5f;
            Camera camera = Group("Main Camera").gameObject.AddComponent<Camera>();
            camera.gameObject.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 5.94f + extension * 0.61f;
            camera.backgroundColor = index >= 7 ? Hex(0x567397) : index >= 4 ? Hex(0x829CB3) : Hex(0x8CAFC1);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(0f, center + 1.90f, -18f);
            camera.transform.LookAt(new Vector3(0f, center, 0f));

            MakeExterior(Group("Exterior"));
            Transform stage = Group("Rescue tower");
            stage.localScale = new Vector3(mission.WidthScale, 1f, 1f);
            MakeBuilding(Group($"{mission.Floors}-floor cutaway", stage), mission, index);
            Transform equipment = Group("Lift equipment", stage);
            LiftCabin blue = MakeCabin(equipment, "Blue lift", -CabinX, -1f, Blue);
            LiftCabin orange = MakeCabin(equipment, "Orange lift", CabinX, 1f, Orange);
            LinkedLiftController lifts = equipment.gameObject.AddComponent<LinkedLiftController>();
            lifts.Configure(blue, orange, top);
            lifts.ResetLifts(new LiftTuning(0, 0, 0, 0));

            Transform residents = Group("Passengers", stage);
            var passengers = new List<PassengerController>();
            Color[] jackets = { Hex(0xECB54F), Hex(0x56A99C), Hex(0x9C7CCC), Hex(0xC86F67), Hex(0x559ACD) };
            Color[] skin = { Hex(0x79503D), Hex(0xD49A77), Hex(0xE3AF87), Hex(0x986246) };
            foreach (Pickup pickup in mission.Pickups)
            {
                float side = pickup.Side == LiftSide.Blue ? -1f : 1f;
                LiftCabin cabin = pickup.Side == LiftSide.Blue ? blue : orange;
                for (int slot = 0; slot < pickup.Count; slot++)
                {
                    int person = passengers.Count;
                    float x = side * (pickup.Count == 1 ? 1.67f : 1.43f + 0.36f * slot);
                    float z = slot % 2 == 0 ? -0.18f : 0.14f;
                    if (mission.HasFire(pickup.Side, pickup.Floor))
                        z -= 0.29f;
                    passengers.Add(MakePassenger(residents, $"{pickup.Side} F{pickup.Floor} resident {slot + 1}",
                        cabin, pickup.Floor - 1, x, z, jackets[person % jackets.Length], skin[person % skin.Length]));
                }
            }

            Transform fireRoot = Group("Fire landings", stage);
            var fires = new List<FireHazard>();
            foreach (FireLanding fire in mission.Fires)
            {
                LiftCabin cabin = fire.Side == LiftSide.Blue ? blue : orange;
                fires.Add(MakeFire(Group($"{fire.Side} F{fire.Floor} hazard", fireRoot), cabin, fire));
            }

            ParticleSystem[] effects =
            {
                MakeRescueEffect(stage, "Roof rescue confetti", -CabinX - 1.65f, Height(top), Blue),
                MakeRescueEffect(stage, "Exit rescue confetti", CabinX + 1.65f, 0f, Orange)
            };

            var ui = new GameObject("HUD", typeof(RectTransform));
            GameHUD hud = ui.AddComponent<GameHUD>();
            Transform events = Group("Event System");
            events.gameObject.AddComponent<EventSystem>();
            events.gameObject.AddComponent<InputSystemUIInputModule>();
            var game = Group("Rescue Mission").gameObject.AddComponent<GameManager>();
            game.Configure(camera, lifts, passengers.ToArray(), fires.ToArray(), effects, hud, index);
            if (index == 0 && HotelSceneArt.IsAvailable)
                HotelSceneArt.Apply(SceneManager.GetActiveScene());
        }

        private static float Height(int floor) => floor * LinkedLiftController.FloorHeight;

        private static void MakeExterior(Transform exterior)
        {
            Cube(exterior, "Plinth", 0f, -0.21f, 0.36f, 5.78f, 0.30f, 2.60f, Rail);
            Cube(exterior, "Site", 0f, -0.48f, 3f, 36f, 0.25f, 24f, Sage);
            for (int i = 0; i < 13; i++)
            {
                float x = (i - 6) * 1.32f;
                float height = 1.9f + (i * 7 % 11) * 0.48f;
                Cube(exterior, "Skyline", x, height / 2f - 0.42f, 8f + i % 3,
                    0.95f + (i % 3) * 0.11f, height, 1.36f, i % 2 == 0 ? Glass : Hex(0x92AFBB));
            }
        }

        private static void MakeBuilding(Transform building, Mission mission, int missionIndex)
        {
            int top = mission.Floors - 1;
            float extension = Height(top - 5);
            Color cladding = missionIndex >= 7 ? Hex(0xAABCCB) : missionIndex >= 4 ? Hex(0xC5C8BA) : Concrete;
            Cube(building, "Blue shaft backing", -CabinX, 4.02f + extension / 2f, 0.73f, 1.06f, 8.02f + extension, 0.17f, Ink);
            Cube(building, "Orange shaft backing", CabinX, 4.02f + extension / 2f, 0.73f, 1.06f, 8.02f + extension, 0.17f, Ink);
            Cube(building, "Central divider", 0f, 3.98f + extension / 2f, 0.38f, 0.17f, 8.06f + extension, 0.86f, Rail);
            foreach (float x in new[] { -0.98f, -0.27f, 0.27f, 0.98f })
                Cube(building, "Continuous guide rail", x, 4.0f + extension / 2f, 0.59f, 0.04f, 8f + extension, 0.08f, Rail);

            for (int floor = 0; floor <= top; floor++)
            {
                float y = Height(floor);
                Transform story = Group("F" + (floor + 1), building, new Vector3(0f, y, 0f));
                for (int side = -1; side <= 1; side += 2)
                {
                    LiftSide liftSide = side < 0 ? LiftSide.Blue : LiftSide.Orange;
                    bool burning = mission.HasFire(liftSide, floor + 1);
                    Color wall = burning ? Sand : (floor + (side + 1) / 2) % 2 == 0 ? Plaster : Sage;
                    Cube(story, "Floor slab", 1.95f * side, -0.075f, 0.1f, 1.73f, 0.15f, 1.72f, cladding);
                    Cube(story, "Rear wall", 1.95f * side, 0.58f, 0.87f, 1.73f, 1.18f, 0.15f, wall);
                    Cube(story, "Outer wall", 2.77f * side, 0.58f, 0.16f, 0.11f, 1.18f, 1.49f, cladding);
                    Cube(story, "Floor edge", 1.95f * side, -0.045f, -0.79f, 1.73f, 0.08f, 0.07f, Rail);

                    bool destination = side < 0 ? floor == top : floor == 0;
                    bool boarding = mission.HasPickup(liftSide, floor + 1);
                    if (destination || boarding)
                        MakeThreshold(story, side, destination);
                    if (destination)
                        MakeExit(story, side);
                    else if (!burning)
                        MakeRoom(story, side, floor, boarding);
                }
            }

            Transform roof = Group("Roof", building, new Vector3(0f, extension, 0f));
            Cube(roof, "Roof parapet", 0f, 7.98f, 0.16f, 5.65f, 0.17f, 1.72f, cladding);
            Cube(roof, "Helipad", -1.83f, 8.08f, 0f, 1.93f, 0.08f, 1.17f, Ink);
            foreach (float x in new[] { -2.72f, -0.94f })
                Cube(roof, "Helipad edge lights", x, 8.14f, 0f, 0.04f, 0.05f, 1.03f, Blue);

            Transform helicopter = Group("Rescue helicopter", roof, new Vector3(-1.63f, 8.20f, 0.02f));
            Shape(helicopter, PrimitiveType.Sphere, "Airframe", -0.04f, 0.16f, 0f, 0.80f, 0.33f, 0.41f, Blue);
            Shape(helicopter, PrimitiveType.Sphere, "Cockpit", 0.17f, 0.20f, -0.035f, 0.42f, 0.23f, 0.37f, Glass);
            Cube(helicopter, "Tail", -0.53f, 0.17f, 0.05f, 0.64f, 0.08f, 0.12f, Blue);
            Cube(helicopter, "Tail fin", -0.80f, 0.25f, 0.05f, 0.13f, 0.20f, 0.08f, Blue);
            Cube(helicopter, "Rotor mast", -0.13f, 0.35f, 0f, 0.06f, 0.12f, 0.06f, Ink);
            Cube(helicopter, "Rotor", -0.13f, 0.42f, 0f, 1.72f, 0.027f, 0.12f, Ink);
            Cube(helicopter, "Front skid", -0.03f, 0f, -0.22f, 0.66f, 0.055f, 0.07f, Ink);
            Cube(helicopter, "Back skid", -0.03f, 0f, 0.22f, 0.66f, 0.055f, 0.07f, Ink);
            Cube(roof, "Rooftop ventilation", 2.21f, 8.23f, 0.38f, 0.63f, 0.36f, 0.48f, Rail);
        }

        private static void MakeThreshold(Transform story, int side, bool destination)
        {
            Color color = side < 0 ? Blue : Orange;
            Cube(story, "Dock strip", 1.23f * side, 0.015f, -0.12f, 0.28f, 0.03f, 1.20f, color);
            for (int light = 0; light < 3; light++)
                Cube(story, "Dock light", (1.15f + light * 0.095f) * side, 0.057f, -0.67f,
                    0.044f, 0.075f, 0.045f, destination ? Mint : color);
        }

        private static void MakeExit(Transform story, int side)
        {
            Color color = side < 0 ? Blue : Orange;
            Cube(story, "Safe zone paint", 2.30f * side, 0.018f, 0f, 0.77f, 0.035f, 0.86f, color);
            Cube(story, "Exit door", 2.48f * side, 0.50f, 0.74f, 0.48f, 1f, 0.065f, Ink);
            Cube(story, "Exit sign", 2.48f * side, 1.07f, 0.69f, 0.31f, 0.09f, 0.055f, Mint);
            for (int i = 0; i < 3; i++)
                Cube(story, "Safe zone markings", (2.08f + 0.20f * i) * side, 0.04f, -0.27f,
                    0.075f, 0.018f, 0.24f, Concrete).localRotation = Quaternion.Euler(0f, 32f, 0f);
        }

        private static void MakeRoom(Transform story, int side, int floor, bool boarding)
        {
            float x = 2.12f * side;
            Cube(story, "Window inset", x, 0.74f, 0.779f, 0.87f, 0.55f, 0.045f, Ink);
            Cube(story, "Window glass", x, 0.74f, 0.744f, 0.78f, 0.45f, 0.025f, Glass);
            Cube(story, "Window mullion", x, 0.74f, 0.724f, 0.045f, 0.49f, 0.018f, Rail);
            if (boarding)
                return;

            if (floor % 3 == 0)
            {
                Cube(story, "Bench", x, 0.10f, 0.41f, 1.00f, 0.19f, 0.42f, Sand);
                Cube(story, "Bench back", x, 0.28f, 0.57f, 1.00f, 0.24f, 0.11f, Sand);
            }
            else if (floor % 3 == 1)
            {
                Cube(story, "Low cabinet", x, 0.16f, 0.50f, 0.82f, 0.32f, 0.34f, Sand);
                Cube(story, "Cabinet trim", x, 0.27f, 0.32f, 0.70f, 0.026f, 0.026f, Ink);
            }
            else
            {
                Cube(story, "Planter", x, 0.12f, 0.40f, 0.32f, 0.24f, 0.25f, Sand);
                Cube(story, "Planter foliage", x, 0.32f, 0.40f, 0.32f, 0.24f, 0.28f, Sage)
                    .localRotation = Quaternion.Euler(15f, 25f, 24f);
            }
        }

        private static LiftCabin MakeCabin(Transform root, string name, float x, float side, Color color)
        {
            Transform cabin = Group(name, root, new Vector3(x, 0f, 0f));
            Cube(cabin, "Visible deck", 0f, -0.056f, 0f, 0.95f, 0.11f, 0.98f, color);
            Cube(cabin, "Header", 0f, 0.98f, 0f, 0.95f, 0.17f, 0.98f, color);
            Cube(cabin, "Rear panel", 0f, 0.47f, 0.46f, 0.88f, 0.91f, 0.07f, Rail);
            Cube(cabin, "Inner panel", -side * 0.432f, 0.46f, 0.03f, 0.07f, 0.91f, 0.81f, color);
            Cube(cabin, "Front door-side post", side * 0.422f, 0.48f, -0.43f, 0.10f, 0.92f, 0.09f, color);
            Cube(cabin, "Rear handle", 0f, 0.50f, 0.40f, 0.62f, 0.064f, 0.05f, Concrete);
            Transform near = Cube(cabin, "Near sliding panel", 0f, 0f, 0f, 0.075f, 0.84f, 0.33f, color);
            Transform far = Cube(cabin, "Far sliding panel", 0f, 0f, 0f, 0.075f, 0.84f, 0.33f, color);

            LiftCabin lift = cabin.gameObject.AddComponent<LiftCabin>();
            lift.Configure(near, far, side);
            return lift;
        }

        private static PassengerController MakePassenger(Transform root, string name, LiftCabin cabin, int floor,
            float x, float z, Color jacket, Color skin)
        {
            Transform passenger = Group(name, root, new Vector3(x, Height(floor), z));
            Transform body = Group("Character", passenger);
            Color trousers = Hex(0x354451);
            Transform leftLeg = Group("Left leg", body, new Vector3(-0.080f, 0.31f, 0f));
            Transform rightLeg = Group("Right leg", body, new Vector3(0.080f, 0.31f, 0f));
            foreach (Transform leg in new[] { leftLeg, rightLeg })
            {
                Cube(leg, "Trouser", 0f, -0.12f, 0f, 0.12f, 0.25f, 0.13f, trousers);
                Cube(leg, "Shoe", 0f, -0.27f, -0.038f, 0.13f, 0.08f, 0.20f, Ink);
            }

            Cube(body, "Jacket", 0f, 0.465f, 0f, 0.27f, 0.30f, 0.19f, jacket);
            Shape(body, PrimitiveType.Sphere, "Head", 0f, 0.72f, -0.017f, 0.28f, 0.28f, 0.25f, skin);
            Shape(body, PrimitiveType.Sphere, "Hair", 0f, 0.799f, 0.025f, 0.29f, 0.16f, 0.25f,
                floor % 2 == 0 ? Ink : Hex(0x51382D));
            foreach (float eye in new[] { -0.052f, 0.052f })
                Cube(body, "Eye", eye, 0.735f, -0.133f, 0.023f, 0.031f, 0.013f, Ink);
            for (int side = -1; side <= 1; side += 2)
            {
                Transform arm = Group(side < 0 ? "Left arm" : "Right arm", body, new Vector3(side * 0.18f, 0.56f, 0f));
                Cube(arm, "Sleeve", 0f, -0.08f, 0f, 0.10f, 0.18f, 0.10f, jacket);
                Shape(arm, PrimitiveType.Sphere, "Hand", 0f, -0.19f, -0.014f, 0.095f, 0.10f, 0.09f, skin);
            }

            body.localRotation = Quaternion.Euler(0f, -Mathf.Sign(x) * 11f, 0f);
            var person = passenger.gameObject.AddComponent<PassengerController>();
            person.Configure(cabin, floor, body, leftLeg, rightLeg, body.Find(x < 0f ? "Right arm" : "Left arm"));
            return person;
        }

        private static FireHazard MakeFire(Transform fire, LiftCabin cabin, FireLanding landing)
        {
            float side = landing.Side == LiftSide.Blue ? -1f : 1f;
            fire.localPosition = new Vector3(side * 2.34f, Height(landing.Floor - 1), 0.46f);
            Mesh flameMesh = FlameMesh();
            var flames = new Transform[3];
            var smoke = new Transform[3];
            for (int i = 0; i < flames.Length; i++)
            {
                flames[i] = Group("Flame", fire, new Vector3((i - 1f) * 0.19f, 0.22f + 0.028f * i, -0.03f * i));
                flames[i].localScale = new Vector3(0.32f, 0.55f, 0.3f);
                flames[i].gameObject.AddComponent<MeshFilter>().sharedMesh = flameMesh;
                flames[i].gameObject.AddComponent<MeshRenderer>().sharedMaterial = Paint(i == 1 ? Hex(0xFFE263) : Hex(0xFF702F));
                smoke[i] = Cube(fire, "Smoke", 0f, 0.63f + i * 0.13f, 0.18f,
                    0.23f, 0.21f, 0.23f, Rail);
                smoke[i].localRotation = Quaternion.Euler(26f, 33f * i, 35f);
            }
            Transform beacon = Group("Warning beacon", fire, new Vector3(-side * 0.36f, 0.96f, -0.27f));
            Cube(beacon, "Warning housing", 0f, 0f, 0f, 0.22f, 0.19f, 0.12f, Ink);
            Cube(beacon, "Warning lens", 0f, 0.045f, -0.08f, 0.14f, 0.09f, 0.05f, Orange);
            var hazard = fire.gameObject.AddComponent<FireHazard>();
            hazard.Configure(flames, smoke, beacon, cabin, landing);
            return hazard;
        }

        private static Mesh FlameMesh()
        {
            const string path = Folder + "/Flame.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh)
                return mesh;

            var a = new Vector3(-0.5f, -0.48f, -0.5f);
            var b = new Vector3(0.5f, -0.48f, -0.5f);
            var c = new Vector3(0.44f, -0.48f, 0.5f);
            var d = new Vector3(-0.44f, -0.48f, 0.5f);
            var tip = new Vector3(0.14f, 0.58f, -0.1f);
            mesh = new Mesh { name = "Faceted flame" };
            mesh.vertices = new[] { a, tip, b, b, tip, c, c, tip, d, d, tip, a, a, b, c, a, c, d };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static ParticleSystem MakeRescueEffect(Transform parent, string name, float x, float y, Color color)
        {
            ParticleSystem effect = Group(name, parent, new Vector3(x, y + 0.28f, -0.31f)).gameObject.AddComponent<ParticleSystem>();
            effect.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = effect.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.048f, 0.088f);
            main.gravityModifier = 0.32f;
            var emission = effect.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)24) });
            effect.GetComponent<ParticleSystemRenderer>().sharedMaterial = Paint(color);
            return effect;
        }

        private static Transform Group(string name, Transform parent = null, Vector3 position = default)
        {
            Transform transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            return transform;
        }

        private static Transform Cube(Transform parent, string name, float x, float y, float z,
            float width, float height, float depth, Color color)
        {
            return Shape(parent, PrimitiveType.Cube, name, x, y, z, width, height, depth, color);
        }

        private static Transform Shape(Transform parent, PrimitiveType type, string name, float x, float y, float z,
            float width, float height, float depth, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = new Vector3(x, y, z);
            shape.transform.localScale = new Vector3(width, height, depth);
            shape.GetComponent<Renderer>().sharedMaterial = Paint(color);
            return shape.transform;
        }

        private static Material Paint(Color color)
        {
            if (Materials.TryGetValue(color, out Material material))
                return material;

            string path = Folder + "/Materials/" + ColorUtility.ToHtmlStringRGB(color) + ".mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Dual Lift Rescue/Blockout"));
                material.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(material, path);
            }

            Materials.Add(color, material);
            return material;
        }

        private static Color Hex(uint value) =>
            new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
    }
}
