using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>Assets of the content types inside chosen folders, optionally their subfolders too.</summary>
    [Serializable]
    public sealed class FoldersRule : DiscoveryRule
    {
        [Tooltip("Project folders to search. Drag folders from the Project window.")]
        [SerializeField] private List<ContentFolder> m_Folders = new List<ContentFolder>();

        [Tooltip("Search the folders' subfolders too.")]
        [SerializeField] private bool m_IncludeSubfolders = true;

        /// <inheritdoc/>
        public override string Description => "Assets of the content types in chosen folders.";

        /// <summary>The folders searched.</summary>
        public IReadOnlyList<ContentFolder> Folders => m_Folders;

        /// <summary>Whether subfolders are searched too.</summary>
        public bool IncludeSubfolders => m_IncludeSubfolders;

        /// <inheritdoc/>
        public override void Discover(DiscoveryContext context)
        {
            List<string> folders = ValidFolders(context);
            foreach (string folder in folders)
            {
                foreach (string path in context.FindAssets(new[] { folder }))
                {
                    if (m_IncludeSubfolders || string.Equals(System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/'), folder, StringComparison.OrdinalIgnoreCase))
                    {
                        context.Add(path, "in " + folder);
                    }
                }
            }
        }

        private List<string> ValidFolders(DiscoveryContext context)
        {
            var folders = new List<string>();
            if (m_Folders.Count == 0)
            {
                context.Error("no folders to search. Add a folder, or remove the rule.");
            }

            foreach (ContentFolder folder in m_Folders)
            {
                if (folder.Folder == null)
                {
                    context.Warning("a folder entry is empty.");
                    continue;
                }

                string path = folder.Path;
                if (path == null)
                {
                    context.Error($"'{AssetDatabase.GetAssetPath(folder.Folder)}' isn't a folder.");
                    continue;
                }

                foreach (string other in folders)
                {
                    if (Overlap(path, other))
                    {
                        context.Warning($"the folders '{other}' and '{path}' overlap; list one of them.");
                    }
                }

                folders.Add(path);
            }

            return folders;
        }

        /// <summary>True when the folders are the same or one contains the other.</summary>
        internal static bool Overlap(string a, string b)
        {
            string folderA = a.TrimEnd('/') + "/";
            string folderB = b.TrimEnd('/') + "/";
            return folderA.StartsWith(folderB, StringComparison.OrdinalIgnoreCase)
                || folderB.StartsWith(folderA, StringComparison.OrdinalIgnoreCase);
        }

        internal List<ContentFolder> EditableFolders => m_Folders;

        internal void SetIncludeSubfolders(bool include)
        {
            m_IncludeSubfolders = include;
        }
    }
}
