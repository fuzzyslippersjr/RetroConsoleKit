using UnityEngine;

namespace FuzzySlippers.RetroConsole
{
    /// <summary>Drives the demo scene: a slow camera sway plus buttons to compare looks. Not needed in a real game.</summary>
    [AddComponentMenu("")]
    public sealed class RetroDemo : MonoBehaviour
    {
        static readonly string[] ConsoleNames = { "PSX", "PSX Horror", "N64" };
        static readonly string[] DisplayNames = { "Clean Pixels", "Consumer TV", "Arcade Monitor", "VHS Tape" };

        public RetroConsoleController controller;
        public Transform spin;
        public Vector3 lookAt;

        int console;
        int display = 1;
        bool effect = true;
        Vector3 home;

        void Start() => home = transform.position;

        void Update()
        {
            // Slow movement is what makes vertex jitter and texture warping visible.
            transform.position = home + new Vector3(Mathf.Sin(Time.time * 0.35f) * 2.4f, Mathf.Sin(Time.time * 0.5f) * 0.25f, 0f);
            transform.LookAt(lookAt);
            if (spin != null)
                spin.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
        }

        // IMGUI is used on purpose: it works with either input system and draws on top of the effect.
        void OnGUI()
        {
            if (controller == null)
                return;

            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUILayout.BeginArea(new Rect(12f, 12f, 430f, 110f), GUI.skin.box);

            bool wantEffect = GUILayout.Toggle(effect, " Retro Console Kit");
            int wantConsole = GUILayout.Toolbar(console, ConsoleNames);
            int wantDisplay = GUILayout.Toolbar(display, DisplayNames);
            if (wantConsole != console || wantDisplay != display || wantEffect != effect)
            {
                console = wantConsole;
                display = wantDisplay;
                effect = wantEffect;
                controller.SetConsoleIndex(console);
                controller.SetDisplayIndex(display);
                controller.SetEffectEnabled(effect);
            }
            GUILayout.EndArea();
        }
    }
}
