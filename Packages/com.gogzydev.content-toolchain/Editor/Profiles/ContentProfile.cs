using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Defines one content directory: the types of content it ships, and the discovery rules that find which assets of
    /// those types go in. Profiles are editor-only assets; the content directory built from one is what players load.
    /// </summary>
    /// <remarks>
    /// The profile takes every asset its Include rules find, minus those its Exclude rules find. Each asset must be a
    /// main asset of one of the content types (or a type derived from one); when several entries match, the most
    /// specific type decides the asset's <see cref="ContentTypeMode"/>.
    /// </remarks>
    [Icon(PackageStyles.ICONS_FOLDER + "ContentProfile.png")]
    [CreateAssetMenu(menuName = "Content Toolchain/Content Profile", fileName = "New Content Profile", order = 0)]
    public sealed class ContentProfile : ScriptableObject
    {
        [Tooltip("The content directory's name, used at runtime and as its folder name. Empty uses the profile's asset name.")]
        [SerializeField] private string m_BuildName;

        [Tooltip("The runtime ScriptableObject types this content directory ships, and how each is included.")]
        [SerializeField] private List<ContentType> m_ContentTypes = new List<ContentType>();

        [Tooltip("Rules that find assets of the content types. The profile takes everything any of them finds.")]
        [SerializeReference] private List<DiscoveryRule> m_IncludeRules = new List<DiscoveryRule> { new EverywhereRule() };

        [Tooltip("Rules whose assets are left out, even when an Include rule found them.")]
        [SerializeReference] private List<DiscoveryRule> m_ExcludeRules = new List<DiscoveryRule>();

        [Tooltip("The folder the content directory is built into, relative to the project folder or absolute. Tokens: {Platform}, {Name}, {Version}, {BuildProfile}.")]
        [SerializeField] private string m_OutputPath = ContentOutputPath.DEFAULT;

        [Tooltip("How the content directory's files are compressed.")]
        [SerializeField] private ContentCompression m_Compression = ContentCompression.LZ4Runtime;

        [Tooltip("Write the uncompressed directory as one archive file instead of loose files.")]
        [SerializeField] private bool m_UseArchive = true;

        [Tooltip("Write type information with the data, so the directory still loads correctly after a content type's fields change. Turning it off makes the directory smaller, but a player must then match the content exactly.")]
        [SerializeField] private bool m_WriteTypeTrees = true;

        /// <summary>The content directory's name: the build name field, or the asset's name when that's empty.</summary>
        public string BuildName => string.IsNullOrWhiteSpace(m_BuildName) ? name : m_BuildName.Trim();

        /// <summary>The profile asset's GUID; empty for a profile that isn't saved as an asset.</summary>
        internal string Guid => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(this));

        /// <summary>The types this profile ships.</summary>
        public IReadOnlyList<ContentType> ContentTypes => m_ContentTypes;

        /// <summary>The rules that find assets. An entry is null when its class was deleted or renamed.</summary>
        public IReadOnlyList<DiscoveryRule> IncludeRules => m_IncludeRules;

        /// <summary>The rules whose assets are left out. An entry is null when its class was deleted or renamed.</summary>
        public IReadOnlyList<DiscoveryRule> ExcludeRules => m_ExcludeRules;

        /// <summary>
        /// Where the content directory is built: relative to the project folder or absolute, with the tokens
        /// <c>{Platform}</c>, <c>{Name}</c>, <c>{Version}</c> and <c>{BuildProfile}</c>.
        /// </summary>
        public string OutputPath => m_OutputPath;

        /// <summary>How the content directory's files are compressed.</summary>
        public ContentCompression Compression => m_Compression;

        /// <summary>Whether an uncompressed directory is written as one archive file; compressed ones always are.</summary>
        public bool UseArchive => m_UseArchive;

        /// <summary>Whether type information is written with the data (the default), so changed content types still load.</summary>
        public bool WriteTypeTrees => m_WriteTypeTrees;

        /// <summary>Runs the profile's rules and returns what it would ship, with the reasons and any rule problems.</summary>
        public DiscoveryResult Discover()
        {
            return ContentDiscovery.Run(this);
        }

        // Editing profiles from code isn't public API yet; tests use these.
        internal List<ContentType> EditableContentTypes => m_ContentTypes;

        internal List<DiscoveryRule> EditableIncludeRules => m_IncludeRules;

        internal List<DiscoveryRule> EditableExcludeRules => m_ExcludeRules;

        internal void SetBuildName(string buildName)
        {
            m_BuildName = buildName;
        }

        internal void SetOutput(string outputPath, ContentCompression compression = ContentCompression.LZ4Runtime, bool writeTypeTrees = true, bool useArchive = true)
        {
            m_OutputPath = outputPath;
            m_Compression = compression;
            m_WriteTypeTrees = writeTypeTrees;
            m_UseArchive = useArchive;
        }
    }
}
