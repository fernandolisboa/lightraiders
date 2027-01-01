using System;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>The extra players that MPPM runs next to the main editor.</summary>
    internal static class VirtualPlayer
    {
        /// <summary>
        /// Which one this is; empty in the main editor and in builds. Mirrors the MPPM detection of FishNet's
        /// CloneChecker: their projects live under Library/VP/.
        /// </summary>
        public static string Name
        {
            get
            {
#if UNITY_EDITOR
                const string Folder = "library/vp/";
                string path = Application.dataPath.ToLowerInvariant();
                int start = path.IndexOf(Folder, StringComparison.Ordinal);
                return start < 0 ? string.Empty : path.Substring(start + Folder.Length).Split('/')[0];
#else
                return string.Empty;
#endif
            }
        }
    }
}
