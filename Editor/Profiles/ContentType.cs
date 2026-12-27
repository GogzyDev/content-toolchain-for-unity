using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>How the assets of a content type are included in a content directory.</summary>
    public enum ContentTypeMode
    {
        /// <summary>Every discovered asset of the type is a content root, loaded when its directory is registered.</summary>
        Root = 0,

        /// <summary>
        /// Discovered assets of the type aren't roots: the build generates a content index for the type, and the index
        /// is the root, so the assets load one at a time by key.
        /// </summary>
        Indexed = 1,
    }

    /// <summary>
    /// One type of content a profile ships, and how. Stored as the script that declares the type, so renaming the class
    /// or moving its file keeps the profile working. Assets of derived types are included too.
    /// </summary>
    [Serializable]
    public struct ContentType
    {
        [Tooltip("The script of a runtime ScriptableObject type. Assets of derived types are included too.")]
        [SerializeField] private MonoScript m_Script;

        [Tooltip("Root: every asset is loaded when its directory is registered. Indexed: assets load one at a time by key, through a generated index.")]
        [SerializeField] private ContentTypeMode m_Mode;

        [Tooltip("Indexed only: the field that identifies each asset, by property path. Empty uses the field marked [ContentKey].")]
        [SerializeField] private string m_KeyPath;

        [Tooltip("Indexed only: the fields copied into the index for queries, by property path. Empty uses the fields marked [ContentIndexValue].")]
        [SerializeField] private List<string> m_ValuePaths;

        /// <summary>Creates an entry for the type declared by <paramref name="script"/>.</summary>
        public ContentType(MonoScript script, ContentTypeMode mode)
        {
            m_Script = script;
            m_Mode = mode;
            m_KeyPath = null;
            m_ValuePaths = null;
        }

        /// <summary>Creates an Indexed entry with its key and values chosen by property path instead of attributes.</summary>
        public ContentType(MonoScript script, string keyPath, IEnumerable<string> valuePaths)
        {
            m_Script = script;
            m_Mode = ContentTypeMode.Indexed;
            m_KeyPath = keyPath;
            m_ValuePaths = valuePaths != null ? new List<string>(valuePaths) : null;
        }

        /// <summary>The script that declares the type, or null when the entry is empty.</summary>
        public MonoScript Script => m_Script;

        /// <summary>How assets of the type are included.</summary>
        public ContentTypeMode Mode => m_Mode;

        /// <summary>
        /// Indexed only: the key field's property path chosen in the profile, or null to use the field marked
        /// <see cref="ContentKeyAttribute"/>.
        /// </summary>
        public string KeyPath => string.IsNullOrWhiteSpace(m_KeyPath) ? null : m_KeyPath.Trim();

        /// <summary>
        /// Indexed only: the property paths of the fields copied into the index, chosen in the profile; empty to use the
        /// fields marked <see cref="ContentIndexValueAttribute"/>.
        /// </summary>
        public IReadOnlyList<string> ValuePaths => (IReadOnlyList<string>)m_ValuePaths ?? Array.Empty<string>();

        /// <summary>The declared type, or null when the script is missing or doesn't compile to a class.</summary>
        public Type Type => m_Script != null ? m_Script.GetClass() : null;
    }
}
