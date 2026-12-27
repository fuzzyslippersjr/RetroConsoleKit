#if !RETRO_URP_17
using UnityEditor;
using UnityEngine;

namespace FuzzySlippers.RetroConsole
{
    /// <summary>
    /// The rest of the kit is skipped by the compiler when URP 17 is missing.
    /// This tells the user why there is no menu, instead of leaving them guessing.
    /// </summary>
    [InitializeOnLoad]
    static class RetroRequirementsCheck
    {
        static RetroRequirementsCheck()
        {
            Debug.LogWarning("Retro Console Kit needs Unity 6 with the Universal Render Pipeline (URP 17 or newer). " +
                             "Install 'Universal RP' from the Package Manager and the kit will switch itself on.");
        }
    }
}
#endif
