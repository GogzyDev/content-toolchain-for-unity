using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The project's Content Toolchain settings, saved in ProjectSettings so they're shared through version control.
    /// Edited on the Project Settings page.
    /// </summary>
    [FilePath("ProjectSettings/ContentToolchainSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ContentToolchainSettings : ScriptableSingleton<ContentToolchainSettings>
    {
        public const string DEFAULT_PROFILE_FOLDER = "Assets/Settings/Content Profiles";

        [SerializeField] private string m_ProfileFolder = DEFAULT_PROFILE_FOLDER;

        /// <summary>The folder new content profiles are created in.</summary>
        public string ProfileFolder
        {
            get => string.IsNullOrWhiteSpace(m_ProfileFolder) ? DEFAULT_PROFILE_FOLDER : Normalize(m_ProfileFolder);
            set
            {
                m_ProfileFolder = value;
                Save(true);
            }
        }

        /// <summary>Why <paramref name="folder"/> can't hold new profiles, or null when it can.</summary>
        public static string ValidateProfileFolder(string folder)
        {
            string normalized = Normalize(folder ?? string.Empty);
            if (normalized != "Assets" && !normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return $"'{folder}' must be inside the Assets folder.";
            }

            foreach (string part in normalized.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    return $"'{folder}' isn't a valid folder path.";
                }
            }

            return null;
        }

        private static string Normalize(string folder)
        {
            return folder.Trim().Replace('\\', '/').TrimEnd('/');
        }
    }
}
