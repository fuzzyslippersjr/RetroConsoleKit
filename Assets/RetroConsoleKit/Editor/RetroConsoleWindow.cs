using UnityEditor;
using UnityEngine;

namespace FuzzySlippers.RetroConsole.Editor
{
    /// <summary>The kit's front door: from a modern scene to a retro one, top to bottom.</summary>
    sealed class RetroConsoleWindow : EditorWindow
    {
        static readonly string[] ConsoleNames = { "PSX", "PSX Horror", "N64" };
        static readonly string[] DisplayNames = { "Clean Pixels", "Consumer TV", "Arcade Monitor", "VHS Tape" };

        RetroConsoleLook console = RetroConsoleLook.Psx;
        RetroDisplayLook display = RetroDisplayLook.ConsumerTv;
        bool selectionOnly;
        bool includeCustomShaders;
        Vector2 scroll;
        string message;

        // Cached, because searching the scene on every repaint is slow in big projects.
        bool installed;
        RetroConsoleVolume settings;

        [MenuItem("Tools/Retro Console Kit/Setup Window", priority = 0)]
        static void Open()
        {
            var window = GetWindow<RetroConsoleWindow>("Retro Console Kit");
            window.minSize = new Vector2(360f, 460f);
        }

        void OnEnable() => Refresh();
        void OnFocus() => Refresh();
        void OnHierarchyChange() => Refresh();

        void Refresh()
        {
            installed = RetroInstaller.IsInstalled();
            settings = RetroInstaller.FindSettings();
            Repaint();
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            Header("1. Pick a look");
            EditorGUI.BeginChangeCheck();
            console = (RetroConsoleLook)GUILayout.Toolbar((int)console, ConsoleNames);
            display = (RetroDisplayLook)GUILayout.Toolbar((int)display, DisplayNames);
            if (EditorGUI.EndChangeCheck() && settings != null)
                ApplyLook();

            Header("2. Turn it on");
            EditorGUILayout.HelpBox(
                installed && settings != null
                    ? "Installed. The Game view shows the effect. Fine-tune it on the Retro Console Volume object."
                    : "Adds a renderer feature to your URP renderers and a volume to this scene, and turns off camera anti-aliasing.",
                installed && settings != null ? MessageType.Info : MessageType.None);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button(installed && settings != null ? "Reapply To This Scene" : "Set Up This Scene", GUILayout.Height(30f)))
                    SetUp();
            }

            Header("3. Convert materials");
            EditorGUILayout.HelpBox(
                "Jitter, warping and texture filtering need Retro Lit materials. Copies are made; your originals are never edited.",
                MessageType.None);
            selectionOnly = EditorGUILayout.ToggleLeft("Only the selected objects", selectionOnly);
            includeCustomShaders = EditorGUILayout.ToggleLeft(
                new GUIContent("Also replace custom shaders", "Water, foliage and similar shaders lose their special behaviour."), includeCustomShaders);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Convert Scene Materials", GUILayout.Height(24f)))
                    Convert();
                if (GUILayout.Button("Restore Originals", GUILayout.Height(24f)))
                    message = $"Restored the original materials on {RetroMaterialConverter.RestoreScene(selectionOnly)} objects.";
            }

            Header("Optional");
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Add Distance Fog") && EditorUtility.DisplayDialog("Add distance fog?",
                        "This replaces the fog settings of the open scene. It cannot be undone with Ctrl+Z, " +
                        "but you can change fog back in Window > Rendering > Lighting > Environment.", "Replace Fog", "Cancel"))
                {
                    RetroInstaller.ApplyFog(console);
                    message = "Fog added. For a seamless horizon, set the camera background to the same colour.";
                }
                if (GUILayout.Button("Create Demo Scene"))
                {
                    RetroDemoBuilder.Create();
                    Refresh();
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("Uninstall Renderer Feature"))
                {
                    message = $"Removed the feature from {RetroInstaller.RemoveFeature()} renderers.";
                    Refresh();
                }
            }

            if (!string.IsNullOrEmpty(message))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(message, MessageType.Info);
            }
            EditorGUILayout.EndScrollView();
        }

        static void Header(string text)
        {
            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        void ApplyLook()
        {
            Undo.RecordObject(settings, "Change Retro Look");
            RetroPresets.Apply(settings, console);
            RetroPresets.Apply(settings, display);
            RetroInstaller.Save(settings);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        void SetUp()
        {
            if (RetroInstaller.FindRenderers().Count == 0)
            {
                message = "No URP renderer found. Assign a URP asset in Project Settings > Graphics first.";
                return;
            }
            RetroInstaller.InstallFeature();
            settings = RetroInstaller.CreateSettings();
            RetroInstaller.PrepareCameras();
            ApplyLook();
            Refresh();
            message = "Done. Next, convert your materials to get the 3D effects.";
        }

        void Convert()
        {
            RetroMaterialConverter.Result result = RetroMaterialConverter.ConvertScene(selectionOnly, includeCustomShaders);
            message = $"Converted {result.materials} materials on {result.renderers} objects.";
            if (result.skipped != null && result.skipped.Count > 0)
            {
                message += $" Skipped {result.skipped.Count} with custom shaders (listed in the Console).";
                Debug.Log("Retro Console Kit skipped these materials:\n" + string.Join("\n", result.skipped));
            }
        }
    }
}
