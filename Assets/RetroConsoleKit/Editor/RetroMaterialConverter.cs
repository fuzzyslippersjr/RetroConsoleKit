using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FuzzySlippers.RetroConsole.Editor
{
    /// <summary>
    /// Swaps scene materials for Retro Lit copies. Originals are never edited, and every copy
    /// remembers where it came from, so the swap can be reversed at any time, not just with Undo.
    /// </summary>
    static class RetroMaterialConverter
    {
        public const string ShaderName = "Retro Console Kit/Retro Lit";
        const string Folder = "Assets/RetroConsoleKit_Generated/Materials";

        public struct Result
        {
            public int materials;
            public int renderers;
            public List<string> skipped;
        }

        /// <summary>Shaders whose look Retro Lit can reproduce. Anything else (water, foliage...) is left alone.</summary>
        static bool IsStandardShader(Shader shader)
        {
            string name = shader.name;
            return name == "Universal Render Pipeline/Lit" || name == "Universal Render Pipeline/Simple Lit"
                || name == "Universal Render Pipeline/Complex Lit" || name == "Universal Render Pipeline/Baked Lit"
                || name == "Universal Render Pipeline/Unlit" || name == "Standard" || name == "Standard (Specular setup)"
                || name.StartsWith("Unlit/") || name.StartsWith("Mobile/") || name.StartsWith("Legacy Shaders/");
        }

        public static Result ConvertScene(bool selectionOnly, bool includeCustomShaders)
        {
            var result = new Result { skipped = new List<string>() };
            var cache = new Dictionary<Material, Material>();
            Shader retro = Shader.Find(ShaderName);
            if (retro == null)
            {
                Debug.LogError("Retro Console Kit: the Retro Lit shader is missing. Reimport the kit.");
                return result;
            }

            int group = BeginUndo("Convert Materials To Retro");
            foreach (Renderer renderer in FindRenderers(selectionOnly))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material original = materials[i];
                    if (original == null || original.shader == null || original.shader == retro)
                        continue;

                    if (!cache.TryGetValue(original, out Material copy))
                    {
                        bool usable = IsStandardShader(original.shader)
                            || (includeCustomShaders && (original.HasTexture("_BaseMap") || original.HasTexture("_MainTex")));
                        if (usable)
                        {
                            copy = GetOrCreateCopy(original, retro);
                            result.materials++;
                        }
                        else
                        {
                            result.skipped.Add($"{original.name} ({original.shader.name})");
                        }
                        cache.Add(original, copy);
                    }

                    if (copy != null)
                    {
                        materials[i] = copy;
                        changed = true;
                    }
                }

                if (changed)
                {
                    Assign(renderer, materials, "Convert Materials To Retro");
                    result.renderers++;
                }
            }
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            return result;
        }

        /// <summary>Puts the original materials back. Returns how many renderers changed.</summary>
        public static int RestoreScene(bool selectionOnly)
        {
            int restored = 0;
            int group = BeginUndo("Restore Original Materials");
            foreach (Renderer renderer in FindRenderers(selectionOnly))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material original = FindOriginal(materials[i]);
                    if (original == null)
                        continue;
                    materials[i] = original;
                    changed = true;
                }

                if (changed)
                {
                    Assign(renderer, materials, "Restore Original Materials");
                    restored++;
                }
            }
            Undo.CollapseUndoOperations(group);
            return restored;
        }

        static int BeginUndo(string name)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(name);
            return Undo.GetCurrentGroup();
        }

        static void Assign(Renderer renderer, Material[] materials, string undoName)
        {
            Undo.RecordObject(renderer, undoName);
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
        }

        static IEnumerable<Renderer> FindRenderers(bool selectionOnly)
        {
            var found = new HashSet<Renderer>();
            if (selectionOnly)
            {
                foreach (GameObject go in Selection.gameObjects)
                {
                    if (!EditorUtility.IsPersistent(go))
                        found.UnionWith(go.GetComponentsInChildren<Renderer>(true));
                }
            }
            else
            {
                found.UnionWith(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            }

            foreach (Renderer renderer in found)
            {
                // Sprites, particles, trails and text have their own shaders and vertex formats.
                bool isMesh = renderer is SkinnedMeshRenderer || (renderer is MeshRenderer && renderer.GetComponent<MeshFilter>() != null);
                if (isMesh)
                    yield return renderer;
            }
        }

        static Material GetOrCreateCopy(Material original, Shader retro)
        {
            RetroInstaller.EnsureFolder(Folder);
            string id = GlobalObjectId.GetGlobalObjectIdSlow(original).ToString();
            string shortId = Hash128.Compute(id).ToString().Substring(0, 6);
            string path = $"{Folder}/{SafeName(original.name)}_{shortId}_Retro.mat";

            // Converting twice reuses the copy, so tweaks made to it are kept.
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var copy = new Material(retro);
            CopyProperties(original, copy);
            AssetDatabase.CreateAsset(copy, path);
            AssetImporter importer = AssetImporter.GetAtPath(path);
            importer.userData = id;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static Material FindOriginal(Material copy)
        {
            if (copy == null)
                return null;
            string path = AssetDatabase.GetAssetPath(copy);
            if (string.IsNullOrEmpty(path) || !path.StartsWith(Folder))
                return null;
            string id = AssetImporter.GetAtPath(path).userData;
            return GlobalObjectId.TryParse(id, out GlobalObjectId parsed)
                ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed) as Material
                : null;
        }

        static string SafeName(string name)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(c, '-');
            return name;
        }

        static void CopyProperties(Material from, Material to)
        {
            string map = from.HasTexture("_BaseMap") && from.GetTexture("_BaseMap") != null ? "_BaseMap" : "_MainTex";
            if (from.HasTexture(map))
            {
                to.SetTexture("_BaseMap", from.GetTexture(map));
                to.SetTextureScale("_BaseMap", from.GetTextureScale(map));
                to.SetTextureOffset("_BaseMap", from.GetTextureOffset(map));
            }

            if (from.HasColor("_BaseColor"))
                to.SetColor("_BaseColor", from.GetColor("_BaseColor"));
            else if (from.HasColor("_Color"))
                to.SetColor("_BaseColor", from.GetColor("_Color"));

            if (from.IsKeywordEnabled("_EMISSION") && from.HasColor("_EmissionColor"))
            {
                to.SetColor("_EmissionColor", from.GetColor("_EmissionColor"));
                if (from.HasTexture("_EmissionMap"))
                    to.SetTexture("_EmissionMap", from.GetTexture("_EmissionMap"));
            }

            to.SetFloat("_Unlit", from.shader.name.Contains("Unlit") ? 1f : 0f);
            if (from.HasFloat("_Cutoff"))
                to.SetFloat("_Cutoff", from.GetFloat("_Cutoff"));
            if (from.HasFloat("_Cull"))
                to.SetFloat("_Cull", from.GetFloat("_Cull"));

            bool transparent = from.renderQueue >= (int)RenderQueue.Transparent;
            bool cutout = from.IsKeywordEnabled("_ALPHATEST_ON")
                || (from.renderQueue >= (int)RenderQueue.AlphaTest && from.renderQueue < (int)RenderQueue.GeometryLast + 1);
            bool additive = from.HasFloat("_Blend") && from.HasFloat("_Surface") && Mathf.Approximately(from.GetFloat("_Blend"), 2f);
            to.SetFloat("_Surface", transparent ? 1f : 0f);
            to.SetFloat("_Blend", additive ? 1f : 0f);
            to.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            if (from.HasFloat("_ReceiveShadows"))
                to.SetFloat("_ReceiveShadows", from.GetFloat("_ReceiveShadows"));
            to.enableInstancing = from.enableInstancing;
            to.globalIlluminationFlags = from.globalIlluminationFlags;
            RetroLitGUI.SetupMaterial(to);
        }
    }
}
