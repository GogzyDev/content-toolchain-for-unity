namespace ContentToolchain
{
    /// <summary>
    /// The outcome of registering one folder found by <see cref="ContentDirectories.RegisterAll"/>, which registers what
    /// it can and reports the rest instead of stopping at the first failure.
    /// </summary>
    public readonly struct ContentRegistration
    {
        internal ContentRegistration(string path, ContentDirectory directory, string error)
        {
            Path = path;
            Directory = directory;
            Error = error;
        }

        /// <summary>The folder.</summary>
        public string Path { get; }

        /// <summary>The registered directory, or null when it failed.</summary>
        public ContentDirectory Directory { get; }

        /// <summary>Why it failed, or null.</summary>
        public string Error { get; }

        /// <summary>True when the folder was registered.</summary>
        public bool Succeeded => Directory != null;
    }
}
