using System;

namespace LightRaiders.Core
{
    /// <summary>
    /// Where the server keeps profiles (ADR-0010). A player's id must be known only to them and the server: whoever
    /// presents it gets the profile. What goes wrong in the storage itself is thrown, never taken for a new player.
    /// </summary>
    public interface IProfileStore
    {
        /// <summary>
        /// An unknown player gets a new profile. A raid still in progress is taken for a crash and closed, so load once
        /// per player while the server runs, before the first save, and share that profile between connections.
        /// </summary>
        LoadedProfile Load(Guid playerId);

        /// <summary>Replaces what was saved, entirely or not at all.</summary>
        void Save(Guid playerId, Profile profile);
    }

    public sealed class LoadedProfile
    {
        public LoadedProfile(Profile profile, ProfileProblem problem = ProfileProblem.None, string keptAt = null)
        {
            Profile = profile;
            Problem = problem;
            KeptAt = keptAt;
        }

        /// <summary>A new one if there was a problem.</summary>
        public Profile Profile { get; }

        public ProfileProblem Problem { get; }

        /// <summary>Where the unusable profile was put aside; null if there was no problem. It can contain the player's id.</summary>
        public string KeptAt { get; }
    }
}
