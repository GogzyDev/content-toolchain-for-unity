using System.IO;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Replaces the tokens in scan folder paths. Scan folders are where startup looks for content directories installed
    /// after the player (DLC, mods); the tokens let one setting work on every machine.
    /// </summary>
    internal static class ScanFolders
    {
        /// <summary>The folder the game is installed in.</summary>
        public const string GAME_FOLDER = "{GameFolder}";

        /// <summary><c>Application.persistentDataPath</c>.</summary>
        public const string PERSISTENT_DATA = "{PersistentData}";

        public static string Resolve(string folder, string gameFolder)
        {
            string resolved = folder.Replace(GAME_FOLDER, gameFolder).Replace(PERSISTENT_DATA, Application.persistentDataPath);
            return Path.GetFullPath(resolved);
        }

        /// <summary>The folder holding the game's executable.</summary>
        public static string PlayerGameFolder()
        {
            string data = Application.dataPath;
            if (Application.platform == RuntimePlatform.OSXPlayer)
            {
                // <Game>.app/Contents: the game folder holds the .app bundle. Not yet tested on macOS.
                return Path.GetDirectoryName(Path.GetDirectoryName(data));
            }

            // <Game>_Data on Windows and Linux. On Android and iOS the game folder is inside the APK or a read-only bundle;
            // a check warns about scan folders using it there.
            return Path.GetDirectoryName(data);
        }
    }
}
