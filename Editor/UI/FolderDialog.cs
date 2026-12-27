using System.IO;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Chooses a project folder with the system's folder dialog, which shows where folders are, unlike Unity's object
    /// picker that lists them by name: returns its asset path, inside Assets or a package.
    /// </summary>
    internal static class FolderDialog
    {
        /// <summary>The chosen folder's asset path, or null when cancelled or not a project folder (the user is told).</summary>
        public static string Choose(string startAssetPath)
        {
            string start = !string.IsNullOrEmpty(startAssetPath) && AssetDatabase.IsValidFolder(startAssetPath) ? Path.GetFullPath(startAssetPath) : Application.dataPath;
            string chosen = EditorUtility.OpenFolderPanel("Choose a Folder", start, string.Empty);
            if (string.IsNullOrEmpty(chosen))
            {
                return null;
            }

            string assetPath = ProjectPath(chosen);
            if (assetPath == null || !AssetDatabase.IsValidFolder(assetPath))
            {
                EditorUtility.DisplayDialog("Not a Project Folder", $"'{chosen}' isn't a folder of this project. Choose a folder inside Assets or inside a package.", "OK");
                return null;
            }

            return assetPath;
        }

        // Inside Assets, an embedded package, or any package the project uses (packages from a registry live outside the
        // project folder).
        internal static string ProjectPath(string fullPath)
        {
            fullPath = Path.GetFullPath(fullPath).Replace('\\', '/').TrimEnd('/');
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/');
            if (fullPath.StartsWith(project + "/", System.StringComparison.Ordinal))
            {
                string relative = fullPath.Substring(project.Length + 1);
                if (relative == "Assets" || relative.StartsWith("Assets/", System.StringComparison.Ordinal) || relative.StartsWith("Packages/", System.StringComparison.Ordinal))
                {
                    return relative;
                }
            }

            foreach (UnityEditor.PackageManager.PackageInfo package in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                string root = Path.GetFullPath(package.resolvedPath).Replace('\\', '/').TrimEnd('/');
                if (fullPath == root || fullPath.StartsWith(root + "/", System.StringComparison.Ordinal))
                {
                    return package.assetPath + fullPath.Substring(root.Length);
                }
            }

            return null;
        }
    }
}
