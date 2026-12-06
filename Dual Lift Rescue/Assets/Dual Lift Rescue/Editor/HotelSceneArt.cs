using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DualLiftRescue
{
    public static class HotelSceneArt
    {
        private const string Folder = PrototypeSceneBuilder.Folder + "/Art/Hotel";
        private const string Meshes = Folder + "/Render Meshes";
        private const float FloorScale = LinkedLiftController.FloorHeight / 3f;
        private const float TrackX = 0.61f;
        private static readonly Matrix4x4 FaceCamera = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f));

        private enum Fit { Prop, Tower, CabBlue, CabOrange, DoorNear, DoorFar }

        public static bool IsAvailable => AssetDatabase.IsValidFolder(Folder + "/Models") &&
            Shader.Find("Dual Lift Rescue/Hotel") != null;

        [MenuItem("Tools/Dual Lift Rescue/Apply Hotel Art to Rescue Mission")]
        public static void ApplyToCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != PrototypeSceneBuilder.ScenePath)
                throw new InvalidOperationException("Open Rescue Mission in Edit Mode to apply the Hotel art.");

            Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save the Hotel scene.");
        }

        public static void Apply(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            Transform tower = Array.Find(roots, root => root.name == "Rescue tower")?.transform;
            Camera camera = Array.Find(roots, root => root.CompareTag("MainCamera"))?.GetComponent<Camera>();
            LinkedLiftController lifts = tower ? tower.GetComponentInChildren<LinkedLiftController>() : null;
            if (!camera || !lifts || !IsAvailable)
                throw new InvalidOperationException("The initialized rescue tower and Hotel model imports are required.");

            Transform landingArt = tower.Find("Hotel");
            if (!landingArt)
                landingArt = tower.Find($"{lifts.Top + 1}-floor cutaway");
            if (!landingArt)
                throw new InvalidOperationException("The rescue tower floor group was not found.");

            Material material = GetMaterial();
            var bake = new ModelBaker(material);
            Mesh lobby = bake.Get("01_Lobby_Shell", Fit.Tower);
            Mesh story = bake.Get("02_Repeatable_Guest_Floor", Fit.Tower);
            Mesh tracks = bake.Get("05_Twin_Track", Fit.Tower);
            Mesh roof = bake.Get("03_Roof_Cap", Fit.Tower);
            Mesh blueCab = bake.Get("10_Rescue_Lift_Blue", Fit.CabBlue);
            Mesh orangeCab = bake.Get("11_Rescue_Lift_Orange", Fit.CabOrange);
            Mesh near = bake.Get("39_Lift_Door_Leaves", Fit.DoorNear);
            Mesh far = bake.Get("39_Lift_Door_Leaves", Fit.DoorFar);
            foreach (string prop in new[]
            {
                "06_Guest_Window", "07_Guest_Door", "08_Ground_Exit", "09_Roof_Exit", "12_Reception_Counter",
                "13_Reception_Sunburst", "14_Hotel_Bed", "15_Nightstand", "16_Bedside_Lamp", "17_Lounge_Chair",
                "18_Round_Side_Table", "19_Floor_Lamp", "20_Wall_Sconce", "21_Ceiling_Light", "23_Linen_Cart",
                "24_Bellhop_Trolley", "25_Suitcase", "26_Planter", "27_Extinguisher", "33_Exit_Indicator",
                "34_Guest_Curtain", "36_Reception_Terminal", "40_Folded_Linen", "41_Flower_Vase",
            })
                bake.Get(prop);

            landingArt.name = "Hotel";
            foreach (Transform child in landingArt.Cast<Transform>().ToArray())
                if (!child.name.StartsWith("F", StringComparison.Ordinal) || !int.TryParse(child.name.AsSpan(1), out _))
                    Object.DestroyImmediate(child.gameObject);

            Mission mission = scene.GetRootGameObjects().Select(r => r.GetComponent<GameManager>())
                .First(g => g).Mission;
            for (int index = 0; index <= lifts.Top; index++)
            {
                Transform floor = landingArt.Find($"F{index + 1}");
                foreach (Transform child in floor.Cast<Transform>().ToArray())
                    if (child.name is not ("Dock strip" or "Dock light" or "Safe zone paint" or "Safe zone markings"))
                        Object.DestroyImmediate(child.gameObject);

                bake.Place(index == 0 ? lobby : story, floor, index == 0 ? "Lobby shell" : "Guest floor shell");
                bake.Place(tracks, floor, "Twin guide rails");
                DressRoom(bake, floor, mission, index, -1);
                DressRoom(bake, floor, mission, index, 1);
            }

            bake.Place(roof, landingArt, "Art Deco roof", 0f, (lifts.Top + 1) * LinkedLiftController.FloorHeight - 0.02f);
            FitCabin(bake, lifts.Blue, blueCab, near, far);
            FitCabin(bake, lifts.Orange, orangeCab, near, far);

            camera.backgroundColor = new Color32(57, 66, 88, 255);
            camera.transform.position = new Vector3(0f, 5.70f, -18f);
            camera.transform.LookAt(new Vector3(0f, 4.32f, 0f));
            camera.orthographicSize = 5.94f;
            FinishCourtyard(scene, camera);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Dual Lift Rescue/Apply Sunlit Courtyard")]
        public static void ApplyCourtyardToCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != PrototypeSceneBuilder.ScenePath || !Camera.main)
                throw new InvalidOperationException("Open Rescue Mission in Edit Mode to apply the courtyard.");

            if (!FinishCourtyard(scene, Camera.main))
                throw new InvalidOperationException("The courtyard shader and both background textures must be imported first.");

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save the courtyard scene.");
        }

        private static bool FinishCourtyard(Scene scene, Camera camera)
        {
            const string courtyard = Folder + "/Courtyard";
            Texture2D portrait = AssetDatabase.LoadAssetAtPath<Texture2D>(courtyard + "/Sunlit Portrait.png");
            Texture2D landscape = AssetDatabase.LoadAssetAtPath<Texture2D>(courtyard + "/Sunlit Landscape.png");
            Shader shader = Shader.Find("Dual Lift Rescue/Hotel Courtyard");
            if (!portrait || !landscape || !shader)
                return false;

            string path = courtyard + "/Sunlit Courtyard.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Portrait", portrait);
            material.SetTexture("_Landscape", landscape);
            EditorUtility.SetDirty(material);

            Transform backdrop = camera.transform.Find("Hotel courtyard");
            if (!backdrop)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Hotel courtyard";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                backdrop = quad.transform;
                backdrop.SetParent(camera.transform, false);
                backdrop.localPosition = new Vector3(0f, 0f, 48f);
                backdrop.localScale = new Vector3(72f, 42f, 1f);
            }
            MeshRenderer renderer = backdrop.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            GameObject exterior = Array.Find(scene.GetRootGameObjects(), root => root.name == "Exterior");
            if (exterior)
            {
                foreach (Transform child in exterior.transform)
                    if (child.name is "Skyline" or "Site")
                        child.gameObject.SetActive(false);

                Transform plinth = exterior.transform.Find("Plinth");
                Material stone = AssetDatabase.LoadAssetAtPath<Material>(PrototypeSceneBuilder.Folder + "/Materials/DBCFBA.mat");
                if (plinth && stone)
                {
                    plinth.GetComponent<MeshRenderer>().sharedMaterial = stone;
                    plinth.localPosition = new Vector3(0f, -0.224f, 0.29f);
                    plinth.localScale = new Vector3(5.84f, 0.165f, 2.16f);
                }
            }
            camera.backgroundColor = new Color32(163, 201, 232, 255);
            return true;
        }

        private static void FitCabin(ModelBaker bake, LiftCabin cabin, Mesh shell, Mesh near, Mesh far)
        {
            Transform root = cabin.transform;
            Transform nearPanel = root.Find("Near sliding panel");
            Transform farPanel = root.Find("Far sliding panel");
            foreach (Transform child in root.Cast<Transform>().ToArray())
                if (child != nearPanel && child != farPanel)
                    Object.DestroyImmediate(child.gameObject);

            bake.Place(shell, root, "Art Deco cab");
            foreach ((Transform panel, Mesh mesh) in new[] { (nearPanel, near), (farPanel, far) })
            {
                panel.localScale = Vector3.one;
                bake.Assign(panel.gameObject, mesh);
            }
        }

        private static void DressRoom(ModelBaker bake, Transform floor, Mission mission, int index, int side)
        {
            bool blue = side < 0;
            LiftSide lift = blue ? LiftSide.Blue : LiftSide.Orange;
            bool exit = index == (blue ? mission.Floors - 1 : 0);
            bool pickup = mission.HasPickup(lift, index + 1);
            bool fire = mission.HasFire(lift, index + 1);
            float x = side * 2.15f;
            bake.Prop("21_Ceiling_Light", floor, x, 1.22f, 0.07f);

            if (exit)
            {
                bake.Prop(blue ? "09_Roof_Exit" : "08_Ground_Exit", floor, x, 0f, 0.57f);
                bake.Prop("33_Exit_Indicator", floor, x, 1.065f, 0.43f);
                if (!blue)
                {
                    bake.Prop("24_Bellhop_Trolley", floor, 1.55f, 0f, 0.23f, .40f);
                    bake.Prop("25_Suitcase", floor, 1.55f, .084f, 0.23f, .40f);
                    bake.Prop("20_Wall_Sconce", floor, 2.71f, 0.60f, 0.55f, .37f);
                }
                return;
            }

            if (index == 0)
            {
                bake.Prop("12_Reception_Counter", floor, x, 0f, 0.06f, .56f);
                bake.Prop("13_Reception_Sunburst", floor, x, .65f, .57f, .51f);
                bake.Prop("36_Reception_Terminal", floor, x + .19f, .63f, -.02f);
                bake.Prop("41_Flower_Vase", floor, x - .28f, .63f, -.04f, .40f);
                return;
            }

            if (fire)
            {
                bake.Prop("27_Extinguisher", floor, side * 1.72f, 0f, .34f);
                return;
            }

            if (pickup)
            {
                // The rear-wall assets leave the dock and passenger route clear.
                bake.Prop("06_Guest_Window", floor, x + side * .20f, .28f, .57f, .36f);
                bake.Prop("34_Guest_Curtain", floor, x + side * .20f, .28f, .49f, .36f);
                return;
            }

            switch ((index + (blue ? 0 : 1)) % 3)
            {
                case 0:
                    bake.Prop("14_Hotel_Bed", floor, x, 0f, .29f);
                    bake.Prop("15_Nightstand", floor, x + side * .56f, 0f, .46f, .34f);
                    bake.Prop("16_Bedside_Lamp", floor, x + side * .56f, .213f, .46f, .34f);
                    break;
                case 1:
                    bake.Prop("17_Lounge_Chair", floor, x - side * .30f, 0f, .32f);
                    bake.Prop("18_Round_Side_Table", floor, x + side * .18f, 0f, .14f);
                    bake.Prop("19_Floor_Lamp", floor, x + side * .51f, 0f, .41f);
                    break;
                default:
                    bake.Prop("07_Guest_Door", floor, x - side * .32f, 0f, .55f, .40f);
                    bake.Prop("23_Linen_Cart", floor, x + side * .34f, 0f, .28f);
                    foreach (float height in new[] { .218f, .566f, .956f })
                        bake.Prop("40_Folded_Linen", floor, x + side * .34f, height * FloorScale, .28f);
                    bake.Prop("26_Planter", floor, x + side * .58f, 0f, .49f, .31f);
                    break;
            }
        }

        private static Material GetMaterial()
        {
            if (!AssetDatabase.IsValidFolder(Meshes))
                AssetDatabase.CreateFolder(Folder, "Render Meshes");

            string path = Folder + "/Hotel Palette.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Dual Lift Rescue/Hotel"));
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private sealed class ModelBaker
        {
            private readonly Material material;
            private readonly Dictionary<(string, Fit), Mesh> meshes = new();

            public ModelBaker(Material material) => this.material = material;

            public Mesh Get(string source, Fit fit = Fit.Prop)
            {
                if (meshes.TryGetValue((source, fit), out Mesh cached))
                    return cached;

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/Models/{source}.fbx");
                if (!prefab)
                    throw new InvalidOperationException($"Missing imported Hotel model {source}.");

                GameObject instance = Object.Instantiate(prefab);
                Mesh rendered;
                try { rendered = Bake(instance, fit); }
                finally { Object.DestroyImmediate(instance); }

                string name = fit is Fit.DoorNear or Fit.DoorFar ? $"{source}_{fit}" : source;
                string path = $"{Meshes}/{name}.asset";
                rendered.name = name;
                Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing)
                {
                    EditorUtility.CopySerialized(rendered, existing);
                    Object.DestroyImmediate(rendered);
                    rendered = existing;
                    EditorUtility.SetDirty(existing);
                }
                else
                {
                    AssetDatabase.CreateAsset(rendered, path);
                }

                meshes.Add((source, fit), rendered);
                return rendered;
            }

            public void Assign(GameObject target, Mesh mesh)
            {
                if (!target.TryGetComponent(out MeshFilter filter))
                    filter = target.AddComponent<MeshFilter>();
                if (!target.TryGetComponent(out MeshRenderer renderer))
                    renderer = target.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            public void Place(Mesh mesh, Transform parent, string name, float x = 0f, float y = 0f, float z = 0f,
                float size = 1f)
            {
                var target = new GameObject(name);
                target.transform.SetParent(parent, false);
                target.transform.localPosition = new Vector3(x, y, z);
                target.transform.localScale = Vector3.one * size;
                Assign(target, mesh);
            }

            public void Prop(string source, Transform parent, float x, float y, float z, float size = FloorScale)
                => Place(Get(source), parent, source.Substring(3).Replace('_', ' '), x, y, z, size);

            private static Mesh Bake(GameObject model, Fit fit)
            {
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var colors = new List<Color>();
                var indices = new List<int>();
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
                {
                    bool door = fit is Fit.DoorNear or Fit.DoorFar;
                    if (door && filter.name.EndsWith(fit == Fit.DoorNear ? "_Right" : "_Left", StringComparison.Ordinal))
                        continue;

                    Mesh mesh = filter.sharedMesh;
                    Matrix4x4 toFront = FaceCamera * filter.transform.localToWorldMatrix;
                    if (door)
                    {
                        toFront = Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)) *
                            Matrix4x4.Translate(-toFront.MultiplyPoint3x4(Vector3.zero)) * toFront;
                    }
                    Matrix4x4 normalTransform = toFront.inverse.transpose;
                    Vector3[] points = mesh.vertices;
                    Vector3[] directions = mesh.normals;
                    Material[] materials = filter.GetComponent<MeshRenderer>().sharedMaterials;

                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        Material source = materials[sub];
                        Color color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
                        color = linear ? color.linear : color;
                        var slots = new Dictionary<int, int>();
                        bool cabWall = fit == Fit.CabBlue && source.name == "MAT_Hotel_Navy" ||
                                       fit == Fit.CabOrange && source.name == "MAT_Hotel_Wine";
                        float boardingSide = fit == Fit.CabBlue ? -1f : 1f;
                        int[] triangles = mesh.GetTriangles(sub);
                        for (int i = 0; i < triangles.Length; i += 3)
                        {
                            if (cabWall && IsCabSide(points, triangles, i, toFront, boardingSide))
                                continue;
                            for (int j = 0; j < 3; j++)
                            {
                                int index = triangles[i + j];
                                if (!slots.TryGetValue(index, out int slot))
                                {
                                    slot = vertices.Count;
                                    slots.Add(index, slot);
                                    Vector3 p = toFront.MultiplyPoint3x4(points[index]);
                                    Vector3 n = normalTransform.MultiplyVector(directions[index]).normalized;
                                    FitPoint(fit, ref p, ref n);
                                    vertices.Add(p);
                                    normals.Add(n);
                                    colors.Add(color);
                                }
                                indices.Add(slot);
                            }
                        }
                    }
                }

                if (vertices.Count == 0)
                    throw new InvalidOperationException($"Hotel model {model.name} produced an empty mesh.");
                var output = new Mesh();
                output.SetVertices(vertices);
                output.SetNormals(normals);
                output.SetColors(colors);
                output.SetTriangles(indices, 0);
                return output;
            }

            private static bool IsCabSide(Vector3[] vertices, int[] triangles, int index, Matrix4x4 transform, float side)
            {
                for (int i = index; i < index + 3; i++)
                {
                    Vector3 p = transform.MultiplyPoint3x4(vertices[triangles[i]]);
                    if (side * p.x < .57f || p.y > 2.04f || Mathf.Abs(p.z) > .53f)
                        return false;
                }
                return true;
            }

            private static void FitPoint(Fit fit, ref Vector3 p, ref Vector3 normal)
            {
                float x = Mathf.Abs(p.x);
                float xScale = 1f;
                float yScale = 1f;
                float zScale = 1f;
                switch (fit)
                {
                    case Fit.Tower:
                        // Keep the rail and doorway centers on the original gameplay coordinates.
                        const float shaftInner = .85f;
                        const float shellInner = 1.68f;
                        const float gameInner = 1.08f;
                        xScale = x <= shaftInner ? TrackX / shaftInner :
                            x <= shellInner ? (gameInner - TrackX) / (shellInner - shaftInner) :
                            (2.91f - gameInner) / (5.90f - shellInner);
                        p.x = Mathf.Sign(p.x) * (x <= shaftInner ? x * xScale :
                            x <= shellInner ? TrackX + (x - shaftInner) * xScale :
                            gameInner + (x - shellInner) * xScale);
                        yScale = FloorScale;
                        zScale = .64f;
                        break;
                    case Fit.CabBlue:
                    case Fit.CabOrange:
                        xScale = .655f;
                        yScale = .426f;
                        zScale = .765f;
                        p.x *= xScale;
                        break;
                    case Fit.DoorNear:
                    case Fit.DoorFar:
                        xScale = .55f;
                        yScale = .428f;
                        zScale = .61f;
                        p.x *= xScale;
                        p.y -= .95f;
                        break;
                }
                p.y *= yScale;
                p.z *= zScale;
                normal = new Vector3(normal.x / xScale, normal.y / yScale, normal.z / zScale).normalized;
            }
        }
    }
}
