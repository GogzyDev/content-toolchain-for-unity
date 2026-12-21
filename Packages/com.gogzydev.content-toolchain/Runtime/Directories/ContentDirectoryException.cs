using System;

namespace ContentToolchain
{
    /// <summary>
    /// Thrown when a content directory can't be registered: the folder isn't a content build, it was built for another
    /// player, or its build name is taken. The message says which and how to fix it.
    /// </summary>
    public sealed class ContentDirectoryException : Exception
    {
        internal ContentDirectoryException(string path, string reason, Exception inner = null)
            : base($"Content Toolchain: can't register the content directory '{path}': {reason}", inner)
        {
            Path = path;
        }

        /// <summary>The folder that couldn't be registered.</summary>
        public string Path { get; }
    }
}
