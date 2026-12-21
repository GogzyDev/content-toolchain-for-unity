using UnityEditor;

namespace ContentToolchain
{
    /// <summary>How one content build runs; profiles hold everything about what's built.</summary>
    public sealed class ContentBuildOptions
    {
        /// <summary>
        /// The target to build for, or null for the active one. Another target is switched to for the build and switched
        /// back after it, which takes a few seconds or more each way.
        /// </summary>
        public BuildTarget? BuildTarget { get; set; }

        /// <summary>Rebuild everything instead of reusing Unity's build cache.</summary>
        public bool CleanBuildCache { get; set; }

        /// <summary>Predict assets that would ship twice before building (the default). The report after the build checks them either way.</summary>
        public bool PredictDuplicates { get; set; } = true;
    }
}
