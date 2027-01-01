using System;
using System.IO;
using System.Text;

namespace LightRaiders.Core
{
    /// <summary>One file per player in a folder of the host.</summary>
    public sealed class FileProfileStore : IProfileStore
    {
        private readonly string _folder;

        public FileProfileStore(string folder) => _folder = folder;

        public LoadedProfile Load(Guid playerId)
        {
            string path = PathOf(playerId);
            FinishSwap(path);

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception exception) when (exception is FileNotFoundException || exception is DirectoryNotFoundException)
            {
                return new LoadedProfile(new Profile());
            }

            ProfileProblem problem = ProfileFormat.Read(text, out Profile profile);
            return problem == ProfileProblem.None
                ? new LoadedProfile(profile)
                : new LoadedProfile(new Profile(), problem, PutAside(path, problem));
        }

        public void Save(Guid playerId, Profile profile)
        {
            string path = PathOf(playerId);
            string temporary = TemporaryOf(path);
            byte[] bytes = Encoding.UTF8.GetBytes(ProfileFormat.Write(profile));

            Directory.CreateDirectory(_folder);
            FinishSwap(path);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }

        /// <summary>
        /// Windows can fail a replace after removing the old file, which leaves the temporary one as the only copy. If
        /// it was a first save cut short instead, it reads as damaged.
        /// </summary>
        private static void FinishSwap(string path)
        {
            string temporary = TemporaryOf(path);
            if (!File.Exists(path) && File.Exists(temporary))
                File.Move(temporary, path);
        }

        private static string PutAside(string path, ProfileProblem problem)
        {
            int number = 1;
            string aside;
            do
                aside = $"{path}.{problem}-{number++}";
            while (File.Exists(aside));

            File.Move(path, aside);
            return aside;
        }

        private static string TemporaryOf(string path) => path + ".tmp";

        private string PathOf(Guid playerId)
        {
            if (playerId == Guid.Empty)
                throw new ArgumentException("A player without an id would share a profile with every other one.", nameof(playerId));

            return Path.Combine(_folder, $"{playerId:N}.xml");
        }
    }
}
