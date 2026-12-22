using System.Collections.Generic;

namespace ContentToolchain
{
    /// <summary>
    /// What startup registers, worked out where the settings live: in a player from the generated runtime settings
    /// asset, in editor Play mode from the project and the user's Play mode content choice. Keeping it separate lets both
    /// run the same startup code.
    /// </summary>
    internal sealed class ContentStartupPlan
    {
        /// <summary>A directory shipped with the player, with the build info read when the player was built.</summary>
        public readonly struct Shipped
        {
            public Shipped(string path, ContentBuildInfo info, Download download = null)
            {
                Path = path;
                Info = info;
                Download = download;
            }

            public string Path { get; }

            /// <summary>The build info, or null to read it from the folder.</summary>
            public ContentBuildInfo Info { get; }

            /// <summary>Where to download the directory into <see cref="Path"/> from first, or null when it's there.</summary>
            public Download Download { get; }
        }

        /// <summary>A shipped directory to download before it's registered (see <see cref="ShippedDownload"/>).</summary>
        public sealed class Download
        {
            public Download(string url, IReadOnlyList<ContentRuntimeSettings.ShippedFile> files, string buildInfoJson)
            {
                Url = url;
                Files = files ?? new List<ContentRuntimeSettings.ShippedFile>();
                BuildInfoJson = buildInfoJson;
            }

            public string Url { get; }
            public IReadOnlyList<ContentRuntimeSettings.ShippedFile> Files { get; }
            public string BuildInfoJson { get; }
        }

        public ContentStartupMode Mode = ContentStartupMode.Automatic;
        public ContentCompatibility.Expectation Expectation;
        public readonly List<Shipped> ShippedDirectories = new List<Shipped>();

        /// <summary>Problems found while making the plan, reported as startup errors.</summary>
        public readonly List<string> Errors = new List<string>();

        /// <summary>Scan folders with their tokens already replaced.</summary>
        public readonly List<string> ScanFolders = new List<string>();
    }
}
