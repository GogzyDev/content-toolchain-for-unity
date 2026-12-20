using System;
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

        /// <summary>Creates an entry for the type declared by <paramref name="script"/>.</summary>
        public ContentType(MonoScript script, ContentTypeMode mode)
        {
            m_Script = script;
            m_Mode = mode;
        }

        /// <summary>The script that declares the type, or null when the entry is empty.</summary>
        public MonoScript Script => m_Script;

        /// <summary>How assets of the type are included.</summary>
        public ContentTypeMode Mode => m_Mode;

        /// <summary>The declared type, or null when the script is missing or doesn't compile to a class.</summary>
        public Type Type => m_Script != null ? m_Script.GetClass() : null;
    }
}
