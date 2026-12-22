namespace ContentToolchain
{
    /// <summary>
    /// A content directory about to be registered, for <see cref="ContentDirectories.Registering"/> handlers that decide
    /// whether the game uses it. It has passed the compatibility check, so <see cref="Info"/> can be trusted.
    /// </summary>
    public sealed class DirectoryRegisteringEventArgs
    {
        internal DirectoryRegisteringEventArgs(string path, ContentBuildInfo info, ContentDirectorySource source)
        {
            Path = path;
            Info = info;
            Source = source;
        }

        /// <summary>The folder, as a full path.</summary>
        public string Path { get; }

        /// <summary>What the build recorded: build name, target, and the project's <see cref="ContentBuildInfo.Metadata"/>.</summary>
        public ContentBuildInfo Info { get; }

        /// <summary>Where it comes from: shipped, found in a scan folder, or registered by the game's code.</summary>
        public ContentDirectorySource Source { get; }

        /// <summary>Why a handler skipped it, or null.</summary>
        public string SkipReason { get; private set; }

        /// <summary>
        /// Leaves the directory unregistered. Not an error: startup logs <paramref name="reason"/> as information, and
        /// <see cref="ContentRegistration.SkipReason"/> reports it.
        /// </summary>
        public void Skip(string reason)
        {
            SkipReason ??= string.IsNullOrWhiteSpace(reason) ? "a Registering handler skipped it." : reason;
        }
    }
}
