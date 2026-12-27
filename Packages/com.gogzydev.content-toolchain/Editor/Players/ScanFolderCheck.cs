using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace ContentToolchain
{
    /// <summary>
    /// Finds scan folders that can't work on a platform, so the mistake shows when the player is built instead of as a
    /// DLC that's silently never found: on Android and iOS the game folder is inside the read-only app package, and the
    /// Web has no folders to scan at all.
    /// </summary>
    internal static class ScanFolderCheck
    {
        /// <summary>Why some of <paramref name="folders"/> find nothing on <paramref name="target"/>, or null.</summary>
        public static string Problem(BuildTarget target, IEnumerable<string> folders)
        {
            List<string> used = folders.Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
            if (target == BuildTarget.WebGL && used.Count > 0)
            {
                return $"the Web has no folders to scan, so the scan folders ({string.Join(", ", used)}) find nothing. Remove them; a web game registers content it downloaded itself with ContentDirectories.Register.";
            }

            if (target == BuildTarget.Android || target == BuildTarget.iOS)
            {
                List<string> inGame = used.Where(f => f.Contains(ScanFolders.GAME_FOLDER)).ToList();
                if (inGame.Count > 0)
                {
                    return $"on {target} the game folder is inside the read-only app package, so the scan folders under {ScanFolders.GAME_FOLDER} ({string.Join(", ", inGame)}) find nothing. Use {ScanFolders.PERSISTENT_DATA} instead.";
                }
            }

            return null;
        }
    }
}
