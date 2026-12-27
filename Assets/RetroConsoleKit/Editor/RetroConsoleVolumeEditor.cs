using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace FuzzySlippers.RetroConsole.Editor
{
    /// <summary>Adds preset buttons above the normal volume settings.</summary>
    [CustomEditor(typeof(RetroConsoleVolume))]
    sealed class RetroConsoleVolumeEditor : VolumeComponentEditor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.LabelField("Console preset", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                Button("PSX", v => RetroPresets.Apply(v, RetroConsoleLook.Psx));
                Button("PSX Horror", v => RetroPresets.Apply(v, RetroConsoleLook.PsxHorror));
                Button("N64", v => RetroPresets.Apply(v, RetroConsoleLook.N64));
            }
            EditorGUILayout.LabelField("Display preset", EditorStyles.miniBoldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                Button("Clean", v => RetroPresets.Apply(v, RetroDisplayLook.CleanPixels));
                Button("TV", v => RetroPresets.Apply(v, RetroDisplayLook.ConsumerTv));
                Button("Arcade", v => RetroPresets.Apply(v, RetroDisplayLook.ArcadeMonitor));
                Button("VHS", v => RetroPresets.Apply(v, RetroDisplayLook.VhsTape));
            }

            if (!RetroInstallState.Installed)
            {
                EditorGUILayout.HelpBox("The renderer feature is missing, so nothing will show.", MessageType.Warning);
                if (GUILayout.Button("Add It Now"))
                {
                    RetroInstaller.InstallFeature();
                    RetroInstallState.Invalidate();
                }
            }

            EditorGUILayout.Space();
            base.OnInspectorGUI();
        }

        void Button(string label, System.Action<RetroConsoleVolume> apply)
        {
            if (!GUILayout.Button(label))
                return;
            foreach (Object t in targets)
            {
                Undo.RecordObject(t, "Apply Retro Preset");
                apply((RetroConsoleVolume)t);
                EditorUtility.SetDirty(t);
            }
            serializedObject.Update();
        }

        /// <summary>Checking every renderer on every repaint would be wasteful, so ask once a second.</summary>
        static class RetroInstallState
        {
            static double nextCheck;
            static bool installed;

            public static bool Installed
            {
                get
                {
                    if (EditorApplication.timeSinceStartup >= nextCheck)
                    {
                        installed = RetroInstaller.IsInstalled();
                        nextCheck = EditorApplication.timeSinceStartup + 1.0;
                    }
                    return installed;
                }
            }

            public static void Invalidate() => nextCheck = 0.0;
        }
    }
}
