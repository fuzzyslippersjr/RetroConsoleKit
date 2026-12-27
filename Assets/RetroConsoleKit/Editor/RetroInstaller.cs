using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FuzzySlippers.RetroConsole.Editor
{
    /// <summary>Wires the kit into a project: renderer feature, scene volume and camera.</summary>
    static class RetroInstaller
    {
        const string VolumeName = "Retro Console Volume";

        /// <summary>Renderers of every quality level, so the look survives a quality change.</summary>
        public static List<ScriptableRendererData> FindRenderers()
        {
            var pipelines = new HashSet<UniversalRenderPipelineAsset>();
            void Add(RenderPipelineAsset asset)
            {
                if (asset is UniversalRenderPipelineAsset urp)
                    pipelines.Add(urp);
            }

            Add(GraphicsSettings.defaultRenderPipeline);
            Add(GraphicsSettings.currentRenderPipeline);
            for (int i = 0; i < QualitySettings.count; i++)
                Add(QualitySettings.GetRenderPipelineAssetAt(i));

            var renderers = new List<ScriptableRendererData>();
            foreach (UniversalRenderPipelineAsset pipeline in pipelines)
            {
                foreach (ScriptableRendererData data in pipeline.rendererDataList)
                {
                    if (data != null && !renderers.Contains(data))
                        renderers.Add(data);
                }
            }
            return renderers;
        }

        public static bool HasFeature(ScriptableRendererData data)
        {
            return data.rendererFeatures.Exists(f => f is RetroConsoleFeature);
        }

        public static bool IsInstalled()
        {
            List<ScriptableRendererData> renderers = FindRenderers();
            return renderers.Count > 0 && renderers.TrueForAll(HasFeature);
        }

        public static int InstallFeature()
        {
            int added = 0;
            foreach (ScriptableRendererData data in FindRenderers())
            {
                if (HasFeature(data) || !EditorUtility.IsPersistent(data))
                    continue;

                var feature = ScriptableObject.CreateInstance<RetroConsoleFeature>();
                feature.name = "Retro Console";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                // Same steps as URP's own "Add Renderer Feature" button.
                var serialized = new SerializedObject(data);
                SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
                SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                feature.Create();
                EditorUtility.SetDirty(feature);
                EditorUtility.SetDirty(data);
                added++;
            }

            if (added > 0)
                AssetDatabase.SaveAssets();
            return added;
        }

        public static int RemoveFeature()
        {
            int removed = 0;
            foreach (ScriptableRendererData data in FindRenderers())
            {
                var serialized = new SerializedObject(data);
                SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
                SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");

                for (int i = features.arraySize - 1; i >= 0; i--)
                {
                    if (features.GetArrayElementAtIndex(i).objectReferenceValue is not RetroConsoleFeature feature)
                        continue;

                    // Clearing first makes DeleteArrayElementAtIndex remove the slot in one call.
                    features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    features.DeleteArrayElementAtIndex(i);
                    if (i < map.arraySize)
                        map.DeleteArrayElementAtIndex(i);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Object.DestroyImmediate(feature, true);
                    removed++;
                }
                EditorUtility.SetDirty(data);
            }

            if (removed > 0)
                AssetDatabase.SaveAssets();
            return removed;
        }

        public static RetroConsoleVolume FindSettings()
        {
            foreach (Volume volume in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (volume.sharedProfile != null && volume.sharedProfile.TryGet(out RetroConsoleVolume settings))
                    return settings;
            }
            return null;
        }

        /// <summary>Adds a global volume with its own profile asset to the open scene.</summary>
        public static RetroConsoleVolume CreateSettings(string profilePath = null)
        {
            RetroConsoleVolume existing = FindSettings();
            if (existing != null)
                return existing;

            string folder = EnsureFolder("Assets/RetroConsoleKit_Generated");
            string sceneName = EditorSceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName))
                sceneName = "Untitled";
            profilePath ??= AssetDatabase.GenerateUniqueAssetPath($"{folder}/{sceneName} Retro Profile.asset");

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            RetroConsoleVolume settings = profile.Add<RetroConsoleVolume>();
            settings.name = nameof(RetroConsoleVolume);
            settings.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(settings, profile);
            RetroPresets.Apply(settings, RetroConsoleLook.Psx);
            RetroPresets.Apply(settings, RetroDisplayLook.CleanPixels);
            Save(settings);

            var go = new GameObject(VolumeName);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = profile;
            go.AddComponent<RetroConsoleController>();
            Undo.RegisterCreatedObjectUndo(go, "Add Retro Console Volume");
            EditorSceneManager.MarkSceneDirty(go.scene);
            return settings;
        }

        /// <summary>Modern anti-aliasing smears the picture before it is shrunk, so it has to go.</summary>
        public static int PrepareCameras()
        {
            int changed = 0;
            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                if (data.antialiasing == AntialiasingMode.None && !camera.allowMSAA)
                    continue;

                Undo.RecordObjects(new Object[] { camera, data }, "Prepare Retro Cameras");
                data.antialiasing = AntialiasingMode.None;
                camera.allowMSAA = false;
                EditorUtility.SetDirty(camera);
                EditorUtility.SetDirty(data);
                EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
                changed++;
            }
            return changed;
        }

        /// <summary>Short draw distance hidden by fog, in the colour of the camera background.</summary>
        public static void ApplyFog(RetroConsoleLook look)
        {
            Color color = look switch
            {
                RetroConsoleLook.PsxHorror => new Color(0.36f, 0.37f, 0.38f),
                RetroConsoleLook.N64 => new Color(0.62f, 0.74f, 0.88f),
                _ => new Color(0.05f, 0.05f, 0.09f)
            };
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = color;
            RenderSettings.fogStartDistance = look == RetroConsoleLook.PsxHorror ? 2f : 10f;
            RenderSettings.fogEndDistance = look == RetroConsoleLook.PsxHorror ? 18f : 45f;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static void Save(RetroConsoleVolume settings)
        {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        public static string EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return path;
            int slash = path.LastIndexOf('/');
            string parent = EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
            return path;
        }
    }
}
