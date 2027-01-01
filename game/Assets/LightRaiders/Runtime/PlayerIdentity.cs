using System;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Who plays on this computer: an id made here once and kept, until accounts replace it (ADR-0010). It works as a
    /// password, so never show or log it.
    /// </summary>
    public static class PlayerIdentity
    {
        private const string Key = "LightRaiders.PlayerId";

        // The virtual players of the editor share these settings, and each is a player of its own.
        public static Guid Load() => Load(Key + VirtualPlayer.Name);

        /// <summary>The id kept under a key of PlayerPrefs, so that tests leave the real one alone.</summary>
        public static Guid Load(string key)
        {
            if (Guid.TryParse(PlayerPrefs.GetString(key), out Guid known) && known != Guid.Empty)
                return known;

            Guid created = Guid.NewGuid();
            PlayerPrefs.SetString(key, created.ToString("N"));
            PlayerPrefs.Save();
            return created;
        }
    }
}
