using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The small file every content build writes into its content directory. It marks the folder as a content build
    /// (so a later build may replace it, and folder scans can find it), and records what the directory was built for,
    /// so registration can refuse a directory that doesn't match the player. Registered directories expose it through
    /// <see cref="ContentDirectory.Info"/>.
    /// </summary>
    [Serializable]
    public sealed class ContentBuildInfo
    {
        /// <summary>The file's name inside the content directory.</summary>
        public const string FILE_NAME = "ContentBuildInfo.json";

        /// <summary>The layout of this file; raised when a field changes meaning.</summary>
        public const int CURRENT_FORMAT_VERSION = 1;

        [SerializeField] private int m_FormatVersion = CURRENT_FORMAT_VERSION;
        [SerializeField] private string m_BuildName;
        [SerializeField] private string m_BuildTarget;
        [SerializeField] private string m_UnityVersion;
        [SerializeField] private string m_PackageVersion;
        [SerializeField] private bool m_WriteTypeTrees;
        [SerializeField] private string m_Compression;
        [SerializeField] private string m_ProfileGuid;
        [SerializeField] private string m_BuiltAt;
        [SerializeField] private string m_LayoutHash;
        [SerializeField] private string[] m_ScriptingDefines = System.Array.Empty<string>();
        [SerializeField] private List<MetadataEntry> m_Metadata = new List<MetadataEntry>();

        // JsonUtility can't write dictionaries.
        [Serializable]
        private struct MetadataEntry
        {
            public string key;
            public string value;
        }

        [NonSerialized] private Dictionary<string, string> m_MetadataLookup;

        internal ContentBuildInfo(string buildName, string buildTarget, string unityVersion, string packageVersion, bool writeTypeTrees, string compression, string profileGuid, DateTime builtAt, string layoutHash, string[] scriptingDefines, IReadOnlyDictionary<string, string> metadata = null)
        {
            if (metadata != null)
            {
                foreach (KeyValuePair<string, string> pair in metadata)
                {
                    m_Metadata.Add(new MetadataEntry { key = pair.Key, value = pair.Value });
                }

                m_Metadata.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
            }

            m_LayoutHash = layoutHash;
            m_ScriptingDefines = scriptingDefines ?? System.Array.Empty<string>();
            m_BuildName = buildName;
            m_BuildTarget = buildTarget;
            m_UnityVersion = unityVersion;
            m_PackageVersion = packageVersion;
            m_WriteTypeTrees = writeTypeTrees;
            m_Compression = compression;
            m_ProfileGuid = profileGuid;
            m_BuiltAt = builtAt.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
        }

        /// <summary>The layout of the build info file itself.</summary>
        public int FormatVersion => m_FormatVersion;

        /// <summary>The content profile's build name; unique among registered directories.</summary>
        public string BuildName => m_BuildName;

        /// <summary>The editor's <c>BuildTarget</c> name the directory was built for.</summary>
        public string BuildTarget => m_BuildTarget;

        /// <summary>The Unity version that built it; players of another version refuse it.</summary>
        public string UnityVersion => m_UnityVersion;

        /// <summary>The Content Toolchain version that built it.</summary>
        public string PackageVersion => m_PackageVersion;

        /// <summary>
        /// Whether type trees were written. Without them a directory loads only in a player whose content types have the
        /// same serialized layout (<see cref="LayoutHash"/>), and never in the editor.
        /// </summary>
        public bool WriteTypeTrees => m_WriteTypeTrees;

        /// <summary>The compression it was built with.</summary>
        public string Compression => m_Compression;

        /// <summary>A hash of the serialized layout of the project's runtime types when it was built.</summary>
        public string LayoutHash => m_LayoutHash;

        /// <summary>
        /// The project's own scripting defines the content's scripts were compiled with (player settings and build profile),
        /// sorted. A player built with other defines may have other serialized fields, so it doesn't ship this content.
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<string> ScriptingDefines => m_ScriptingDefines ?? System.Array.Empty<string>();

        /// <summary>The GUID of the content profile it was built from.</summary>
        public string ProfileGuid => m_ProfileGuid;

        /// <summary>When it was built, in UTC; <see cref="DateTime.MinValue"/> when the file doesn't say.</summary>
        public DateTime BuiltAt => DateTime.TryParse(m_BuiltAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime builtAt) ? builtAt : DateTime.MinValue;

        /// <summary>
        /// The key/value strings the project's <c>ContentBuildEvents.ProfileBuilding</c> handlers added when it was built:
        /// a DLC's display name, the game version it needs, a mod's author. Empty when none were added.
        /// </summary>
        public IReadOnlyDictionary<string, string> Metadata
        {
            get
            {
                if (m_MetadataLookup == null)
                {
                    m_MetadataLookup = new Dictionary<string, string>();
                    foreach (MetadataEntry entry in m_Metadata ?? new List<MetadataEntry>())
                    {
                        if (!string.IsNullOrEmpty(entry.key))
                        {
                            m_MetadataLookup[entry.key] = entry.value ?? string.Empty;
                        }
                    }
                }

                return m_MetadataLookup;
            }
        }

        internal string ToJson()
        {
            return JsonUtility.ToJson(this, true);
        }

        /// <summary>Reads a build info file's text; null when it isn't one.</summary>
        internal static ContentBuildInfo FromJson(string json)
        {
            try
            {
                ContentBuildInfo info = JsonUtility.FromJson<ContentBuildInfo>(json);
                return info != null && !string.IsNullOrEmpty(info.m_BuildName) ? info : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
