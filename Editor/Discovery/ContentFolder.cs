using System;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>A reference to a project folder that keeps working when the folder is renamed or moved.</summary>
    [Serializable]
    public struct ContentFolder
    {
        [SerializeField] private DefaultAsset m_Folder;

        /// <summary>A folder reference for <see cref="FoldersRule"/>; <paramref name="folder"/> is a project folder asset.</summary>
        public ContentFolder(DefaultAsset folder)
        {
            m_Folder = folder;
        }

        /// <summary>The folder asset, or null when the entry is empty.</summary>
        public DefaultAsset Folder => m_Folder;

        /// <summary>The folder's project path, such as "Assets/Content", or null when it's empty or not a folder.</summary>
        public string Path
        {
            get
            {
                if (m_Folder == null)
                {
                    return null;
                }

                string path = AssetDatabase.GetAssetPath(m_Folder);
                return AssetDatabase.IsValidFolder(path) ? path : null;
            }
        }
    }
}
