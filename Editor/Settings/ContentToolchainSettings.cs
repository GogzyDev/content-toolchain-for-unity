using System;
using System.Collections.Generic;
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

        public const string DEFAULT_STREAMING_ASSETS_FOLDER = "Content";

        [SerializeField] private string m_ProfileFolder = DEFAULT_PROFILE_FOLDER;

        [SerializeField] private string m_StreamingAssetsFolder = DEFAULT_STREAMING_ASSETS_FOLDER;
        [SerializeField] private ContentStartupMode m_StartupMode = ContentStartupMode.Automatic;
        [SerializeField] private ContentCompatibilityMode m_Compatibility = ContentCompatibilityMode.Strict;
        [SerializeField] private List<string> m_ScanFolders = new List<string>();

        /// <summary>
        /// The folder under StreamingAssets that holds the content directories a player ships; each content directory
        /// in it is registered at startup.
        /// </summary>
        public string StreamingAssetsFolder
        {
            get => string.IsNullOrWhiteSpace(m_StreamingAssetsFolder) ? DEFAULT_STREAMING_ASSETS_FOLDER : Normalize(m_StreamingAssetsFolder);
            set
            {
                m_StreamingAssetsFolder = value;
                Save(true);
            }
        }

        /// <summary>When startup registers the shipped directories and the scan folders.</summary>
        public ContentStartupMode StartupMode
        {
            get => m_StartupMode;
            set
            {
                m_StartupMode = value;
                Save(true);
            }
        }

        /// <summary>
        /// How strictly registration checks content directories. Strict refuses any directory that may not load
        /// correctly; Lenient registers those with a warning (another Unity version, or no type trees and changed
        /// fields), which saves rebuilding content for every test player during development.
        /// </summary>
        public ContentCompatibilityMode Compatibility
        {
            get => m_Compatibility;
            set
            {
                m_Compatibility = value;
                Save(true);
            }
        }

        /// <summary>
        /// Folders whose content directories startup registers after the shipped ones, in list order. Paths may use
        /// {GameFolder} and {PersistentData}; missing folders are skipped.
        /// </summary>
        public IReadOnlyList<string> ScanFolders => m_ScanFolders;

        /// <summary>Replaces the scan folders.</summary>
        public void SetScanFolders(IEnumerable<string> folders)
        {
            m_ScanFolders = new List<string>(folders);
            Save(true);
        }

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
