using Unity.Loading;

namespace ContentToolchain
{
    /// <summary>Where a registered content directory came from.</summary>
    public enum ContentDirectorySource
    {
        /// <summary>Shipped with the player, in its StreamingAssets, and registered at startup.</summary>
        Shipped = 0,

        /// <summary>Found in a scan folder at startup (DLC or mods installed next to the game, for example).</summary>
        Scanned = 1,

        /// <summary>Registered by the game's own code.</summary>
        Runtime = 2,
    }

    /// <summary>
    /// A content directory registered through <see cref="ContentDirectories"/>: Unity's handle plus what the build
    /// recorded about it, so code and tools can tell directories apart by build name instead of by path.
    /// </summary>
    public sealed class ContentDirectory
    {
        internal ContentDirectory(string path, ContentBuildInfo info, ContentDirectorySource source, ContentDirectoryHandle handle)
        {
            Path = path;
            Info = info;
            Source = source;
            Handle = handle;
        }

        /// <summary>The content profile's build name, unique among registered directories.</summary>
        public string BuildName => Info.BuildName;

        /// <summary>The folder it was registered from.</summary>
        public string Path { get; }

        /// <summary>What the content build recorded about it.</summary>
        public ContentBuildInfo Info { get; }

        /// <summary>Where it came from.</summary>
        public ContentDirectorySource Source { get; }

        /// <summary>Unity's handle, for <c>ContentLoadManager</c> calls of your own.</summary>
        public ContentDirectoryHandle Handle { get; }

        /// <inheritdoc/>
        public override string ToString()
        {
            return $"{BuildName} ({Source}, {Path})";
        }
    }
}
