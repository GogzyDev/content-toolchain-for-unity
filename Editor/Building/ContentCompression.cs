using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// How a content directory's files are compressed: Unity's <see cref="BuildCompression"/> values, as an enum so a
    /// profile can store the choice.
    /// </summary>
    public enum ContentCompression
    {
        /// <summary>No compression. Without Archive, the build writes loose files instead of one archive.</summary>
        Uncompressed = 0,

        /// <summary>No compression, in the layout Unity uses for content it recompresses at runtime.</summary>
        UncompressedRuntime = 1,

        /// <summary>LZ4 (high compression variant): a little smaller than <see cref="LZ4Runtime"/>, slower to build.</summary>
        LZ4 = 2,

        /// <summary>LZ4 (fast variant), the default: fast to build and to load, slightly larger than <see cref="LZ4"/>.</summary>
        LZ4Runtime = 3,

        /// <summary>
        /// LZMA: the smallest files, but very slow to load, since the whole stream is decompressed again for each read;
        /// registering a 6 MB directory took over a minute. Not recommended.
        /// </summary>
        LZMA = 4,
    }

    internal static class ContentCompressionExtensions
    {
        public static BuildCompression ToBuildCompression(this ContentCompression compression)
        {
            switch (compression)
            {
                case ContentCompression.UncompressedRuntime:
                    return BuildCompression.UncompressedRuntime;
                case ContentCompression.LZ4:
                    return BuildCompression.LZ4;
                case ContentCompression.LZ4Runtime:
                    return BuildCompression.LZ4Runtime;
                case ContentCompression.LZMA:
                    return BuildCompression.LZMA;
                default:
                    return BuildCompression.Uncompressed;
            }
        }
    }
}
