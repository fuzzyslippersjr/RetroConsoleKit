using UnityEngine;

namespace FuzzySlippers.RetroConsole
{
    /// <summary>Caps the whole game at a console-like frame rate while enabled.</summary>
    [AddComponentMenu("Retro Console Kit/Retro Frame Rate")]
    public sealed class RetroFrameRate : MonoBehaviour
    {
        [Range(15, 60)] public int targetFrameRate = 30;

        int previousTarget;
        int previousVSync;

        void OnEnable()
        {
            previousTarget = Application.targetFrameRate;
            previousVSync = QualitySettings.vSyncCount;
            // VSync overrides targetFrameRate, so it has to be off for the cap to work.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
        }

        void OnDisable()
        {
            Application.targetFrameRate = previousTarget;
            QualitySettings.vSyncCount = previousVSync;
        }
    }
}
