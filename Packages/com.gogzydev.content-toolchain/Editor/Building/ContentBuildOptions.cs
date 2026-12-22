using System.Collections.Generic;

namespace ContentToolchain
{
    /// <summary>How one content build runs; profiles hold everything about what's built.</summary>
    public sealed class ContentBuildOptions
    {
        /// <summary>Rebuild everything instead of reusing Unity's build cache.</summary>
        public bool CleanBuildCache { get; set; }

        /// <summary>
        /// Content profiles that ship with the ones built, though not built now (for example those a player includes from
        /// earlier builds). They're checked together with the built ones, and duplicates compare with their last builds.
        /// Null compares with the profiles linked to the same players as the built ones, or every other profile built
        /// for the target when none is linked.
        /// </summary>
        internal IReadOnlyList<ContentProfile> ShippedWith { get; set; }

        /// <summary>Predict assets that would ship twice before building (the default). The report after the build checks them either way.</summary>
        public bool PredictDuplicates { get; set; } = true;
    }
}
