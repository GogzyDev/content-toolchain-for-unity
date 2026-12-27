using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Assets of the content types inside every folder whose path matches a pattern, such as <c>**/Content</c>, so new
    /// content folders are picked up without editing the profile.
    /// </summary>
    [Serializable]
    public sealed class FolderPatternRule : DiscoveryRule
    {
        [Tooltip("A folder path pattern: ** is any number of folders, * any part of a folder name, ? one character. Examples: **/Content, Assets/Game/*/Data. Assets in matching folders and their subfolders are found.")]
        [SerializeField] private string m_Pattern = "**/Content";

        /// <inheritdoc/>
        public override string Description => "Assets of the content types in folders whose path matches a pattern.";

        /// <summary>The folder path pattern.</summary>
        public string Pattern => m_Pattern;

        /// <inheritdoc/>
        public override void Discover(DiscoveryContext context)
        {
            Regex regex = FolderGlob.ToRegex(m_Pattern);
            if (regex == null)
            {
                context.Error("the pattern is empty. Enter one, such as **/Content.");
                return;
            }

            foreach (string path in context.FindAssets())
            {
                string folder = FolderGlob.FindMatchingFolder(regex, path);
                if (folder != null)
                {
                    context.Add(path, "in " + folder);
                }
            }
        }

        internal void SetPattern(string pattern)
        {
            m_Pattern = pattern;
        }
    }
}
