using UnityEngine;
using UnityEngine.Rendering;

namespace FuzzySlippers.RetroConsole
{
    /// <summary>
    /// Change the look while the game runs, for example from an options menu.
    /// Buttons and dropdowns can call the public methods directly.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    [AddComponentMenu("Retro Console Kit/Retro Console Controller")]
    public sealed class RetroConsoleController : MonoBehaviour
    {
        RetroConsoleVolume settings;

        /// <summary>Live settings. Changes affect this session only, never the profile asset.</summary>
        public RetroConsoleVolume Settings
        {
            get
            {
                if (settings == null)
                {
                    // Volume.profile makes a private copy the first time it is used.
                    VolumeProfile profile = GetComponent<Volume>().profile;
                    if (!profile.TryGet(out settings))
                        settings = profile.Add<RetroConsoleVolume>();
                }
                return settings;
            }
        }

        public void SetEffectEnabled(bool on) => Settings.enable.Override(on);

        public void SetConsole(RetroConsoleLook look) => RetroPresets.Apply(Settings, look);

        public void SetDisplay(RetroDisplayLook look) => RetroPresets.Apply(Settings, look);

        /// <summary>For UI dropdowns: 0 PSX, 1 PSX Horror, 2 N64.</summary>
        public void SetConsoleIndex(int index) => SetConsole((RetroConsoleLook)Mathf.Clamp(index, 0, 2));

        /// <summary>For UI dropdowns: 0 Clean Pixels, 1 Consumer TV, 2 Arcade Monitor, 3 VHS Tape.</summary>
        public void SetDisplayIndex(int index) => SetDisplay((RetroDisplayLook)Mathf.Clamp(index, 0, 3));
    }
}
