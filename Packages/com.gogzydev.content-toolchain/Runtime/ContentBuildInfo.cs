using System;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The small file every content build writes into its content directory. It marks the folder as a content build
    /// (so a later build may replace it, and folder scans can find it), and records what the directory was built for,
    /// so registration can refuse a directory that doesn't match the player.
    /// </summary>
    [Serializable]
    internal sealed class ContentBuildInfo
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

        public ContentBuildInfo(string buildName, string buildTarget, string unityVersion, string packageVersion, bool writeTypeTrees, string compression, string profileGuid, DateTime builtAt)
        {
            m_BuildName = buildName;
            m_BuildTarget = buildTarget;
            m_UnityVersion = unityVersion;
            m_PackageVersion = packageVersion;
            m_WriteTypeTrees = writeTypeTrees;
            m_Compression = compression;
            m_ProfileGuid = profileGuid;
            m_BuiltAt = builtAt.ToUniversalTime().ToString("o");
        }

        public int FormatVersion => m_FormatVersion;

        public string BuildName => m_BuildName;

        /// <summary>The editor's <c>BuildTarget</c> name the directory was built for.</summary>
        public string BuildTarget => m_BuildTarget;

        public string UnityVersion => m_UnityVersion;

        public string PackageVersion => m_PackageVersion;

        public bool WriteTypeTrees => m_WriteTypeTrees;

        public string Compression => m_Compression;

        /// <summary>The GUID of the content profile it was built from.</summary>
        public string ProfileGuid => m_ProfileGuid;

        /// <summary>When it was built, in UTC, as ISO 8601.</summary>
        public string BuiltAt => m_BuiltAt;

        public string ToJson()
        {
            return JsonUtility.ToJson(this, true);
        }

        /// <summary>Reads a build info file's text; null when it isn't one.</summary>
        public static ContentBuildInfo FromJson(string json)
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
