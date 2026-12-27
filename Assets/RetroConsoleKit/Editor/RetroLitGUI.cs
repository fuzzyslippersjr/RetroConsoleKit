using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FuzzySlippers.RetroConsole.Editor
{
    /// <summary>Inspector of the Retro Lit shader. Also turns its settings into blend states and keywords.</summary>
    public sealed class RetroLitGUI : ShaderGUI
    {
        static readonly string[] SurfaceNames = { "Opaque", "Transparent" };
        static readonly string[] BlendNames = { "Alpha", "Additive (glows, lasers, magic)" };
        // Indexed by CullMode, which names the hidden side; artists think of the visible one.
        static readonly string[] VisibleFaceNames = { "Both", "Back", "Front" };

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty Find(string name) => FindProperty(name, properties);

            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField("Surface", EditorStyles.boldLabel);
            editor.TexturePropertySingleLine(new GUIContent("Texture"), Find("_BaseMap"), Find("_BaseColor"));
            editor.TextureScaleOffsetProperty(Find("_BaseMap"));
            Popup(editor, "Type", Find("_Surface"), SurfaceNames);
            if (Find("_Surface").floatValue > 0.5f)
                Popup(editor, "Blending", Find("_Blend"), BlendNames);
            Popup(editor, "Render Face", Find("_Cull"), VisibleFaceNames);
            Toggle(editor, "Alpha Cutout", Find("_AlphaClip"));
            if (Find("_AlphaClip").floatValue > 0.5f)
                editor.ShaderProperty(Find("_Cutoff"), "Cutoff", 1);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Lighting", EditorStyles.boldLabel);
            editor.ShaderProperty(Find("_Unlit"), "Unlit");
            Toggle(editor, "Receive Shadows", Find("_ReceiveShadows"));
            editor.ShaderProperty(Find("_VertexColor"), new GUIContent("Vertex Colors",
                "Multiplies by the colours painted on the mesh, the classic way to fake shadows and lamps."));
            editor.TexturePropertySingleLine(new GUIContent("Emission"), Find("_EmissionMap"), Find("_EmissionColor"));
            editor.TexturePropertySingleLine(new GUIContent("Fake Chrome", "A sphere map (matcap) picture. This is how 90s games made metal."),
                Find("_EnvMap"), Find("_EnvColor"));
            editor.ShaderProperty(Find("_EnvStrength"), "Chrome Strength", 1);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Retro (on top of the volume settings)", EditorStyles.boldLabel);
            editor.ShaderProperty(Find("_SnapStrength"), "Vertex Jitter");
            editor.ShaderProperty(Find("_AffineStrength"), new GUIContent("Texture Warp",
                "Lower this on big floors and walls, or add more polygons to them, if the warping is too strong."));
            editor.ShaderProperty(Find("_FilterOverride"), "Texture Filter");

            EditorGUILayout.Space();
            editor.EnableInstancingField();
            editor.LightmapEmissionProperty();
            int queueOffset = EditorGUILayout.IntSlider("Sorting Priority", (int)Find("_QueueOffset").floatValue, -50, 50);

            if (EditorGUI.EndChangeCheck())
            {
                if (queueOffset != (int)Find("_QueueOffset").floatValue)
                {
                    editor.RegisterPropertyChangeUndo("Sorting Priority");
                    Find("_QueueOffset").floatValue = queueOffset;
                }
                foreach (Object target in editor.targets)
                    SetupMaterial((Material)target);
            }
        }

        public override void ValidateMaterial(Material material) => SetupMaterial(material);

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            if (material.GetTexture("_BaseMap") == null && oldShader != null && oldShader.name == "Standard")
            {
                // Built-in names survive in the saved material, but no longer belong to a property.
                var serialized = new SerializedObject(material);
                SerializedProperty textures = serialized.FindProperty("m_SavedProperties.m_TexEnvs");
                for (int i = 0; i < textures.arraySize; i++)
                {
                    SerializedProperty entry = textures.GetArrayElementAtIndex(i);
                    if (entry.FindPropertyRelative("first").stringValue == "_MainTex")
                        material.SetTexture("_BaseMap", entry.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture);
                }
            }
            SetupMaterial(material);
        }

        public static void SetupMaterial(Material m)
        {
            bool transparent = m.GetFloat("_Surface") > 0.5f;
            bool additive = transparent && m.GetFloat("_Blend") > 0.5f;
            bool cutout = m.GetFloat("_AlphaClip") > 0.5f;

            m.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            m.SetFloat("_ZWrite", transparent ? 0f : 1f);
            m.SetOverrideTag("RenderType", transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
            m.SetShaderPassEnabled("ShadowCaster", !transparent);
            m.SetShaderPassEnabled("DepthOnly", !transparent);
            m.SetShaderPassEnabled("DepthNormalsOnly", !transparent);

            RenderQueue queue = transparent ? RenderQueue.Transparent : cutout ? RenderQueue.AlphaTest : RenderQueue.Geometry;
            m.renderQueue = (int)queue + (int)m.GetFloat("_QueueOffset");

            CoreUtils.SetKeyword(m, "_SURFACE_TYPE_TRANSPARENT", transparent);
            CoreUtils.SetKeyword(m, "_ADDITIVE_ON", additive);
            CoreUtils.SetKeyword(m, "_ALPHATEST_ON", cutout);
            CoreUtils.SetKeyword(m, "_RECEIVE_SHADOWS_OFF", m.GetFloat("_ReceiveShadows") < 0.5f);
            CoreUtils.SetKeyword(m, "_ENVMAP_ON", m.GetFloat("_EnvStrength") > 0f && m.GetTexture("_EnvMap") != null);
            CoreUtils.SetKeyword(m, "_EMISSION", m.GetColor("_EmissionColor").maxColorComponent > 0f);
        }

        static void Popup(MaterialEditor editor, string label, MaterialProperty property, string[] names)
        {
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int value = EditorGUILayout.Popup(label, (int)property.floatValue, names);
            if (EditorGUI.EndChangeCheck())
            {
                editor.RegisterPropertyChangeUndo(label);
                property.floatValue = value;
            }
            EditorGUI.showMixedValue = false;
        }

        static void Toggle(MaterialEditor editor, string label, MaterialProperty property)
        {
            EditorGUI.showMixedValue = property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            bool value = EditorGUILayout.Toggle(label, property.floatValue > 0.5f);
            if (EditorGUI.EndChangeCheck())
            {
                editor.RegisterPropertyChangeUndo(label);
                property.floatValue = value ? 1f : 0f;
            }
            EditorGUI.showMixedValue = false;
        }
    }
}
