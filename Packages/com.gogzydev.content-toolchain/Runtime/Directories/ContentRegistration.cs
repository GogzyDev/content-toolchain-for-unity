namespace ContentToolchain
{
    /// <summary>
    /// The outcome of registering one folder found by <see cref="ContentDirectories.RegisterAll(string)"/>, which registers what
    /// it can and reports the rest instead of stopping at the first failure.
    /// </summary>
    public readonly struct ContentRegistration
    {
        internal ContentRegistration(string path, ContentDirectory directory, string error, string skipReason)
        {
            Path = path;
            Directory = directory;
            Error = error;
            SkipReason = skipReason;
        }

        /// <summary>The folder.</summary>
        public string Path { get; }

        /// <summary>The registered directory, or null when it failed.</summary>
        public ContentDirectory Directory { get; }

        /// <summary>Why it failed, or null.</summary>
        public string Error { get; }

        /// <summary>Why a <see cref="ContentDirectories.Registering"/> handler skipped it, or null.</summary>
        public string SkipReason { get; }

        /// <summary>True when the folder was registered.</summary>
        public bool Succeeded => Directory != null;
    }
}
