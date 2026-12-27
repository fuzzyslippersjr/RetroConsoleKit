using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FuzzySlippers.RetroConsole.Editor
{
    /// <summary>
    /// Builds a small night-time courtyard out of code, so the kit ships without third-party art.
    /// Everything it makes is a normal asset that can be reused or deleted.
    /// </summary>
    static class RetroDemoBuilder
    {
        const string Folder = "Assets/RetroConsoleKit_Generated/Demo";

        public static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            RetroInstaller.EnsureFolder(Folder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Saved first, so the volume profile is named after the scene.
            EditorSceneManager.SaveScene(scene, $"{Folder}/RetroDemo.unity");

            Material cobble = MakeMaterial("Cobble", MakeTexture("Cobble", 64, Cobble), new Vector2(1f, 1f));
            Material brick = MakeMaterial("Brick", MakeTexture("Brick", 64, Brick), new Vector2(1f, 1f));
            Material crate = MakeMaterial("Crate", MakeTexture("Crate", 64, Crate), new Vector2(1f, 1f));
            Material iron = MakeMaterial("Iron", MakeTexture("Iron", 32, Iron), new Vector2(1f, 1f));
            Material lamp = MakeMaterial("Lamp", null, Vector2.one);
            lamp.SetColor("_BaseColor", new Color(1f, 0.8f, 0.45f));
            lamp.SetColor("_EmissionColor", new Color(1.6f, 1.05f, 0.45f));
            Material gold = MakeMaterial("Gold", null, Vector2.one);
            gold.SetColor("_BaseColor", new Color(1f, 0.75f, 0.2f));
            gold.SetTexture("_EnvMap", MakeTexture("Chrome", 64, Chrome, FilterMode.Bilinear));
            gold.SetColor("_EnvColor", new Color(1.3f, 1f, 0.45f));
            gold.SetFloat("_EnvStrength", 0.8f);
            foreach (Material m in new[] { lamp, gold })
            {
                RetroLitGUI.SetupMaterial(m);
                EditorUtility.SetDirty(m);
            }

            // Large surfaces are subdivided, just like the originals did to tame the texture warping.
            Mesh floor = SaveMesh("Floor", Grid(12, 12, 16f, 16f, 8f, 8f));
            Mesh wall = SaveMesh("Wall", Grid(8, 3, 16f, 5f, 8f, 2.5f));
            Mesh box = SaveMesh("Box", Box());
            Mesh ring = SaveMesh("Ring", Torus(12, 6, 0.55f, 0.2f));

            Place("Floor", floor, cobble, Vector3.zero, Quaternion.identity, Vector3.one);
            Quaternion upright = Quaternion.Euler(-90f, 0f, 0f);
            Place("Wall North", wall, brick, new Vector3(0f, 2.5f, 8f), upright, Vector3.one);
            Place("Wall West", wall, brick, new Vector3(-8f, 2.5f, 0f), Quaternion.Euler(0f, -90f, 0f) * upright, Vector3.one);
            Place("Wall East", wall, brick, new Vector3(8f, 2.5f, 0f), Quaternion.Euler(0f, 90f, 0f) * upright, Vector3.one);
            Place("Wall South", wall, brick, new Vector3(0f, 2.5f, -8f), Quaternion.Euler(0f, 180f, 0f) * upright, Vector3.one);

            Place("Crate A", box, crate, new Vector3(-2.6f, 0.6f, 2.2f), Quaternion.Euler(0f, 18f, 0f), Vector3.one * 1.2f);
            Place("Crate B", box, crate, new Vector3(-1.2f, 0.5f, 3f), Quaternion.Euler(0f, -12f, 0f), Vector3.one);
            Place("Crate C", box, crate, new Vector3(-2.2f, 1.65f, 2.5f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 0.9f);

            foreach (Vector3 p in new[] { new Vector3(-5f, 0f, 5f), new Vector3(5f, 0f, 5f), new Vector3(5f, 0f, -5f), new Vector3(-5f, 0f, -5f) })
            {
                Place("Lamp Post", box, iron, p + Vector3.up * 1.4f, Quaternion.identity, new Vector3(0.18f, 2.8f, 0.18f));
                Place("Lamp", box, lamp, p + Vector3.up * 3f, Quaternion.identity, Vector3.one * 0.45f);
                var light = new GameObject("Lamp Light").AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.72f, 0.4f);
                light.intensity = 9f;
                light.range = 8f;
                light.transform.position = p + new Vector3(-Mathf.Sign(p.x) * 0.5f, 2.7f, -Mathf.Sign(p.z) * 0.5f);
            }

            Place("Pedestal", box, iron, new Vector3(1.6f, 0.4f, 1.6f), Quaternion.identity, new Vector3(1f, 0.8f, 1f));
            GameObject spinning = Place("Gold Ring", ring, gold, new Vector3(1.6f, 1.75f, 1.6f), Quaternion.identity, Vector3.one);

            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 1f);
            moon.intensity = 0.7f;
            moon.shadows = LightShadows.Hard;
            moon.transform.rotation = Quaternion.Euler(48f, 35f, 0f);

            Color sky = new Color(0.05f, 0.05f, 0.11f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.17f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 6f;
            RenderSettings.fogEndDistance = 22f;

            var camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = sky;
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            camera.transform.position = new Vector3(0f, 1.9f, -5.5f);
            camera.transform.LookAt(new Vector3(0f, 1.1f, 1.5f));

            RetroInstaller.InstallFeature();
            RetroConsoleVolume settings = RetroInstaller.CreateSettings($"{Folder}/RetroDemo Profile.asset");
            RetroPresets.Apply(settings, RetroConsoleLook.Psx);
            RetroPresets.Apply(settings, RetroDisplayLook.ConsumerTv);
            RetroInstaller.Save(settings);
            RetroInstaller.PrepareCameras();

            var demo = camera.gameObject.AddComponent<RetroDemo>();
            demo.controller = Object.FindFirstObjectByType<RetroConsoleController>();
            demo.spin = spinning.transform;
            demo.lookAt = new Vector3(0f, 1.1f, 1.5f);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Retro demo ready. Press Play and use the buttons in the corner to switch looks.");
        }

        static GameObject Place(string name, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            return go;
        }

        // ---------- Assets. Existing ones are updated in place, so running this twice is safe. ----------

        static Material MakeMaterial(string name, Texture2D texture, Vector2 tiling)
        {
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(RetroMaterialConverter.ShaderName));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", tiling);
            RetroLitGUI.SetupMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = $"{Folder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        static Texture2D MakeTexture(string name, int size, Func<int, int, int, Color> paint, FilterMode filter = FilterMode.Point)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, paint(x, y, size));
            }
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = filter;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------- Textures ----------

        static float Hash(int x, int y)
        {
            float v = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        static Color Shade(Color c, float amount) => new Color(c.r * amount, c.g * amount, c.b * amount);

        static Color Cobble(int x, int y, int size)
        {
            int row = y / 16;
            int sx = (x + (row % 2) * 8) % size;
            int column = sx / 16;
            float dx = (sx % 16 - 7.5f) / 7.5f, dy = (y % 16 - 7.5f) / 7.5f;
            float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 0.7f + new Vector2(dx, dy).magnitude * 0.4f;
            if (edge > 0.93f)
                return Shade(new Color(0.17f, 0.17f, 0.2f), 0.8f + 0.4f * Hash(x, y));
            float light = 0.8f + 0.25f * (dy - dx) * 0.5f + 0.3f * Hash(column + 9, row + 3) + 0.14f * Hash(x, y);
            return Shade(new Color(0.46f, 0.47f, 0.52f), light);
        }

        static Color Brick(int x, int y, int size)
        {
            int row = y / 8;
            int sx = (x + (row % 2) * 8) % size;
            if (y % 8 == 0 || sx % 16 == 0)
                return Shade(new Color(0.3f, 0.27f, 0.26f), 0.8f + 0.3f * Hash(x, y));
            float light = 0.65f + 0.4f * Hash(sx / 16, row + 40) + 0.18f * Hash(x, y);
            if (y % 8 == 7 || sx % 16 == 1)
                light *= 1.2f;
            return Shade(new Color(0.58f, 0.3f, 0.24f), light);
        }

        static Color Crate(int x, int y, int size)
        {
            int ex = Mathf.Min(x, size - 1 - x), ey = Mathf.Min(y, size - 1 - y);
            int border = Mathf.Min(ex, ey);
            float grain = 0.85f + 0.22f * Hash(x / 6, y) + 0.08f * Hash(x, y);
            bool brace = Mathf.Abs(x - y) < 6;
            bool nail = border >= 3 && border <= 4 && Mathf.Abs(ex - ey) <= 1;
            if (nail)
                return new Color(0.2f, 0.18f, 0.17f);
            if (border == 0 || border == 8 || (!brace && border > 8 && (Mathf.Abs(x - y) < 8 || y % 12 == 0)))
                return Shade(new Color(0.27f, 0.17f, 0.09f), grain);
            return Shade(border < 8 || brace ? new Color(0.68f, 0.47f, 0.26f) : new Color(0.5f, 0.33f, 0.18f), grain);
        }

        static Color Iron(int x, int y, int size) => Shade(new Color(0.24f, 0.26f, 0.3f), 0.8f + 0.45f * Hash(x / 2, y / 2));

        static Color Chrome(int x, int y, int size)
        {
            // A blurry horizon: sky above, bright band, dark ground. Enough to read as polished metal.
            float v = y / (float)(size - 1);
            float u = x / (float)(size - 1);
            float horizon = 0.5f + 0.06f * Mathf.Sin(u * 9f);
            float value = v > horizon
                ? Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(horizon, 1f, v))
                : Mathf.Lerp(0.55f, 0.08f, Mathf.InverseLerp(horizon, horizon - 0.12f, v)) + 0.25f * Mathf.InverseLerp(0.3f, 0f, v);
            float glint = Mathf.Clamp01(1f - new Vector2(u - 0.32f, v - 0.74f).magnitude * 8f);
            return Color.white * Mathf.Clamp01(value + glint) + new Color(0f, 0f, 0f, 1f);
        }

        // ---------- Meshes ----------

        /// <summary>Flat grid facing up.</summary>
        static Mesh Grid(int columns, int rows, float width, float depth, float tileX, float tileY)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int y = 0; y <= rows; y++)
            {
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns, v = y / (float)rows;
                    vertices.Add(new Vector3((u - 0.5f) * width, 0f, (v - 0.5f) * depth));
                    uvs.Add(new Vector2(u * tileX, v * tileY));
                    if (x == columns || y == rows)
                        continue;
                    int i = y * (columns + 1) + x;
                    triangles.AddRange(new[] { i, i + columns + 1, i + 1, i + 1, i + columns + 1, i + columns + 2 });
                }
            }
            return Build(vertices, uvs, triangles);
        }

        static Mesh Box()
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (Vector3 normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(up, normal);
                int i = vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    float u = corner is 1 or 2 ? 1f : 0f, v = corner >= 2 ? 1f : 0f;
                    vertices.Add(normal * 0.5f - right * (u - 0.5f) + up * (v - 0.5f));
                    uvs.Add(new Vector2(u, v));
                }
                triangles.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            return Build(vertices, uvs, triangles);
        }

        static Mesh Torus(int segments, int sides, float radius, float thickness)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float a = s / (float)segments * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int t = 0; t <= sides; t++)
                {
                    float b = t / (float)sides * Mathf.PI * 2f;
                    Vector3 normal = outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    vertices.Add(outward * radius + normal * thickness);
                    normals.Add(normal);
                    uvs.Add(new Vector2(s / (float)segments * 6f, t / (float)sides));
                    if (s == segments || t == sides)
                        continue;
                    int i = s * (sides + 1) + t;
                    triangles.AddRange(new[] { i, i + sides + 1, i + 1, i + 1, i + sides + 1, i + sides + 2 });
                }
            }
            Mesh mesh = Build(vertices, uvs, triangles);
            // Computed normals would leave a visible seam where the ring closes.
            mesh.SetNormals(normals);
            return mesh;
        }

        static Mesh Build(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
