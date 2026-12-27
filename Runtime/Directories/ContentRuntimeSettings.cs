using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The project's Content Toolchain settings as a player reads them, with the list of directories it ships. A player
    /// build generates it and preloads it, so it's loaded before the first scene; its <c>OnEnable</c> starts the
    /// player's content startup, the earliest point where both the engine and these settings are available. It exists
    /// only for the length of a build; nobody edits it.
    /// </summary>
    internal sealed class ContentRuntimeSettings : ScriptableObject
    {
        /// <summary>
        /// A shipped directory: where it is under the StreamingAssets subfolder, its build info, and its files, for
        /// platforms that can't list StreamingAssets and download it first (WebGL).
        /// </summary>
        [Serializable]
        public struct ShippedDirectory
        {
            public string relativePath;
            public string buildInfoJson;
            public List<ShippedFile> files;
        }

        /// <summary>A file of a shipped directory: its path in the directory, with forward slashes, and its size.</summary>
        [Serializable]
        public struct ShippedFile
        {
            public string path;
            public long size;
        }

        [SerializeField] private string m_StreamingAssetsFolder;
        [SerializeField] private ContentStartupMode m_StartupMode;
        [SerializeField] private ContentCompatibilityMode m_Compatibility;
        [SerializeField] private List<string> m_ScanFolders = new List<string>();
        [SerializeField] private List<ShippedDirectory> m_Shipped = new List<ShippedDirectory>();
        [SerializeField] private string m_BuildTarget;
        [SerializeField] private string m_LayoutHash;

        internal void Initialize(string streamingAssetsFolder, ContentStartupMode mode, ContentCompatibilityMode compatibility, IEnumerable<string> scanFolders, IEnumerable<ShippedDirectory> shipped, string buildTarget, string layoutHash)
        {
            m_StreamingAssetsFolder = streamingAssetsFolder;
            m_StartupMode = mode;
            m_Compatibility = compatibility;
            m_ScanFolders = new List<string>(scanFolders);
            m_Shipped = new List<ShippedDirectory>(shipped);
            m_BuildTarget = buildTarget;
            m_LayoutHash = layoutHash;
        }

        internal IReadOnlyList<ShippedDirectory> Shipped => m_Shipped;

#if !UNITY_EDITOR
        private void OnEnable()
        {
            // Runs while the player starts, before the first scene's Awake. Only what startup needs is safe here: some
            // engine APIs (Time, for one) aren't available yet.
            ContentDirectories.Begin(MakePlan());
#if DEBUG
            ContentSnapshotSender.Listen();
#endif
        }
#endif

        internal ContentStartupPlan MakePlan()
        {
            var plan = new ContentStartupPlan
            {
                Mode = m_StartupMode,
                Expectation = new ContentCompatibility.Expectation(m_BuildTarget, Application.unityVersion, m_LayoutHash, false, m_Compatibility),
            };
            string root = Path.Combine(Application.streamingAssetsPath, m_StreamingAssetsFolder ?? string.Empty);
            foreach (ShippedDirectory shipped in m_Shipped)
            {
                string path = Path.Combine(root, shipped.relativePath);
                ContentBuildInfo info = ContentBuildInfo.FromJson(shipped.buildInfoJson);
#if UNITY_WEBGL && !UNITY_EDITOR
                // StreamingAssets is a URL on the web: download the directory into the browser's storage first.
                string local = Path.Combine(Application.persistentDataPath, ShippedDownload.FOLDER, m_StreamingAssetsFolder ?? string.Empty, shipped.relativePath);
                plan.ShippedDirectories.Add(new ContentStartupPlan.Shipped(local, info, new ContentStartupPlan.Download(path, shipped.files, shipped.buildInfoJson)));
#else
                plan.ShippedDirectories.Add(new ContentStartupPlan.Shipped(path, info));
#endif
            }

            foreach (string folder in m_ScanFolders)
            {
                plan.ScanFolders.Add(ScanFolders.Resolve(folder, ScanFolders.PlayerGameFolder()));
            }

            return plan;
        }
    }
}
