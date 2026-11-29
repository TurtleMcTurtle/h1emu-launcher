using System;
using System.IO;
using System.Linq;

namespace H1Emu_Launcher.Classes
{
    static class GameInstall
    {
        private const string SUPPORTED_GAME_HASH = "bc5b3ab6"; // Just Survive: 22nd December 2016

        // Present in a folder from the moment a download into it starts until the download succeeds. The
        // game executable can be complete while other files aren't, so it can't be relied on by itself.
        private const string INCOMPLETE_DOWNLOAD_MARKER = ".download-incomplete";

        public static string GetGameHash(Stream gameExecutable)
        {
            Crc32 crc32 = new();
            return string.Concat(crc32.ComputeHash(gameExecutable).Select(b => b.ToString("x2")));
        }

        public static bool IsSupportedHash(string hash) => hash == SUPPORTED_GAME_HASH;

        // True if the folder holds a complete copy of the supported version, patched or not
        public static bool IsGameFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || IsIncompleteDownload(folder))
                return false;

            try
            {
                string gamePath = Path.Combine(folder, "h1z1.exe");
                if (!File.Exists(gamePath))
                    return false;

                // Shared read access so that detection also works while the game is running
                using FileStream stream = new(gamePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return IsSupportedHash(GetGameHash(stream));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static bool IsIncompleteDownload(string folder) => File.Exists(Path.Combine(folder, INCOMPLETE_DOWNLOAD_MARKER));

        public static void MarkDownloadStarted(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, INCOMPLETE_DOWNLOAD_MARKER), string.Empty);
        }

        public static void MarkDownloadFinished(string folder) => File.Delete(Path.Combine(folder, INCOMPLETE_DOWNLOAD_MARKER));
    }
}
